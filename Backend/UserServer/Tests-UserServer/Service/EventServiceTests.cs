using DTO.Event;
using Service;
using Tests_UserServer.Fakes;
using Entities;
using Grpc.Core;
using Proto = Kin.Events;
using GrpcClient;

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

    public class GetEventByIdAsync
    {
        public abstract class TestContext
        {
            protected FakeEventGrpcClient eventClient = null!;
            protected FakeUserRepository userRepository = null!;
            protected EventService eventService = null!;

            protected const long EventId = 100;

            [SetUp]
            public void SetUp()
            {
                eventClient = new FakeEventGrpcClient();
                userRepository = new FakeUserRepository();

                eventService = new EventService(
                    eventClient,
                    userRepository);
            }

            protected User SeedUser(string name)
            {
                return userRepository.Seed(
                    new User(name, $"{name.ToLower()}@example.com"));
            }

            protected static EventDetailsGrpcResponse CreateEvent(
                List<long>? hostIds = null,
                long participantCount = 0,
                int maxParticipants = 10,
                List<ParticipantGrpcResponse>? signedUpUsers = null,
                List<ParticipantGrpcResponse>? waitingListUsers = null,
                EventStatus status = EventStatus.Active)
            {
                return new EventDetailsGrpcResponse(
                    EventId,
                    "Test event",
                    "Short description",
                    "Long description",
                    "Aarhus",
                    maxParticipants,
                    new DateTime(2030, 1, 1, 12, 0, 0),
                    hostIds ?? [],
                    participantCount,
                    signedUpUsers ?? [],
                    waitingListUsers ?? [],
                    status
                );
            }

            protected static ParticipantGrpcResponse CreateParticipant(
                long userId,
                DateTime? signupTime = null,
                int placeOnWaitingList = 0)
            {
                return new ParticipantGrpcResponse(
                    userId,
                    signupTime ?? new DateTime(2029, 12, 1, 10, 0, 0),
                    placeOnWaitingList
                );
            }
        }

        [TestFixture]
        public class GivenAnonymousUser : TestContext
        {
            [Test]
            public async Task ReturnsDefaultUserRelation()
            {
                var host = SeedUser("Host");

                eventClient.EventDetails = CreateEvent(
                    hostIds: [host.Id],
                    signedUpUsers: [CreateParticipant(20)],
                    waitingListUsers: [CreateParticipant(30, placeOnWaitingList: 2)]
                );

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    null);

                Assert.Multiple(() =>
                {
                    Assert.That(result.IsHost, Is.False);
                    Assert.That(result.IsSignedUp, Is.False);
                    Assert.That(result.IsOnWaitingList, Is.False);
                    Assert.That(result.PlaceOnWaitingList, Is.EqualTo(0));
                    Assert.That(result.Participants, Is.Null);
                });
            }
        }

        [TestFixture]
        public class GivenAuthenticatedUser : TestContext
        {
            [Test]
            public async Task ReturnsDefaultUserRelationWhenUserIsNotParticipating()
            {
                var host = SeedUser("Host");
                var user = SeedUser("User");

                eventClient.EventDetails = CreateEvent(
                    hostIds: [host.Id],
                    signedUpUsers: [CreateParticipant(20)],
                    waitingListUsers: [CreateParticipant(30, placeOnWaitingList: 2)]
                );

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    user.Id);

                Assert.Multiple(() =>
                {
                    Assert.That(result.IsHost, Is.False);
                    Assert.That(result.IsSignedUp, Is.False);
                    Assert.That(result.IsOnWaitingList, Is.False);
                    Assert.That(result.PlaceOnWaitingList, Is.EqualTo(0));
                    Assert.That(result.Participants, Is.Null);
                });
            }

            [Test]
            public async Task SetsIsSignedUpWhenUserIsSignedUp()
            {
                var host = SeedUser("Host");
                var user = SeedUser("User");

                eventClient.EventDetails = CreateEvent(
                    hostIds: [host.Id],
                    signedUpUsers: [CreateParticipant(user.Id)]
                );

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    user.Id);

                Assert.Multiple(() =>
                {
                    Assert.That(result.IsHost, Is.False);
                    Assert.That(result.IsSignedUp, Is.True);
                    Assert.That(result.IsOnWaitingList, Is.False);
                    Assert.That(result.Participants, Is.Null);
                });
            }

            [Test]
            public async Task SetsWaitingListPositionWhenUserIsOnWaitingList()
            {
                var host = SeedUser("Host");
                var user = SeedUser("User");

                eventClient.EventDetails = CreateEvent(
                    hostIds: [host.Id],
                    waitingListUsers:
                    [
                        CreateParticipant(
                            user.Id,
                            placeOnWaitingList: 3)
                    ]
                );

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    user.Id);

                Assert.Multiple(() =>
                {
                    Assert.That(result.IsHost, Is.False);
                    Assert.That(result.IsSignedUp, Is.False);
                    Assert.That(result.IsOnWaitingList, Is.True);
                    Assert.That(result.PlaceOnWaitingList, Is.EqualTo(3));
                    Assert.That(result.Participants, Is.Null);
                });
            }
        }

        [TestFixture]
        public class GivenHost : TestContext
        {
            [Test]
            public async Task ReturnsHostAndParticipantDetails()
            {
                var host = SeedUser("Host");
                var participant1 = SeedUser("Participant1");
                var participant2 = SeedUser("Participant2");

                var signupTime1 = new DateTime(2029, 12, 1, 10, 0, 0);
                var signupTime2 = new DateTime(2029, 12, 2, 10, 0, 0);

                eventClient.EventDetails = CreateEvent(
                    hostIds: [host.Id],
                    participantCount: 2,
                    signedUpUsers:
                    [
                        CreateParticipant(participant1.Id, signupTime1),
                        CreateParticipant(participant2.Id, signupTime2)
                    ],
                    waitingListUsers:
                    [
                        CreateParticipant(99, placeOnWaitingList: 1)
                    ]
                );

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    host.Id);

                Assert.Multiple(() =>
                {
                    Assert.That(result.IsHost, Is.True);
                    Assert.That(result.IsSignedUp, Is.False);
                    Assert.That(result.IsOnWaitingList, Is.False);

                    Assert.That(result.Hosts, Has.Count.EqualTo(1));
                    Assert.That(result.Hosts[0].Id, Is.EqualTo(host.Id));
                    Assert.That(result.Hosts[0].Name, Is.EqualTo("Host"));

                    Assert.That(result.Participants, Is.Not.Null);
                    Assert.That(result.Participants, Has.Count.EqualTo(2));

                    Assert.That(result.Participants![0].UserId,
                        Is.EqualTo(participant1.Id));
                    Assert.That(result.Participants[0].Name,
                        Is.EqualTo("Participant1"));
                    Assert.That(result.Participants[0].SignupTime,
                        Is.EqualTo(signupTime1));

                    Assert.That(result.Participants[1].UserId,
                        Is.EqualTo(participant2.Id));
                    Assert.That(result.Participants[1].Name,
                        Is.EqualTo("Participant2"));
                    Assert.That(result.Participants[1].SignupTime,
                        Is.EqualTo(signupTime2));
                });
            }
        }

        [TestFixture]
public class UpdateEventAsync
{
    private FakeEventGrpcClient eventClient = null!;
    private EventService eventService = null!;
    private UpdateEventRequest request = null!;

    [SetUp]
    public void SetUp()
    {
        eventClient = new FakeEventGrpcClient();

        eventService = new EventService(
            eventClient,
            new FakeUserRepository());

        request = new UpdateEventRequest
        {
            Title = "Updated event",
            ShortDescription = "Short description",
            LongDescription = "Long description",
            Location = "Aarhus",
            MaxParticipants = 20,
            DateTime = new DateTime(2030, 1, 1, 18, 0, 0)
        };

        eventClient.UpdateResponse = new EventResponse(
            Id: 17L,
            Title: request.Title,
            ShortDescription: request.ShortDescription,
            LongDescription: request.LongDescription,
            Location: request.Location,
            MaxParticipants: request.MaxParticipants,
            DateTime: request.DateTime,
            HostIds: [1L],
            Status: EventStatus.Active
        );
    }

    [Test]
    public async Task DelegatesUpdateToGrpcClient()
    {
        await eventService.UpdateEventAsync(17L, 1L, request);

        Assert.Multiple(() =>
        {
            Assert.That(eventClient.LastUpdatedEventId,
                Is.EqualTo(17L));

            Assert.That(eventClient.LastUpdatingUserId,
                Is.EqualTo(1L));

            Assert.That(eventClient.LastUpdateRequest,
                Is.SameAs(request));

            Assert.That(eventClient.UpdateCalls,
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ReturnsUpdatedEvent()
    {
        var result = await eventService.UpdateEventAsync(
            17L, 1L, request);

        Assert.That(result,
            Is.SameAs(eventClient.UpdateResponse));
    }

    [TestCase(StatusCode.InvalidArgument)]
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
            async () => await eventService.UpdateEventAsync(
                17L, 1L, request));

        Assert.That(exception, Is.SameAs(failure));
    }
}

        [TestFixture]
        public class GivenEventCapacity : TestContext
        {
            [Test]
            public async Task CalculatesAvailableSpots()
            {
                eventClient.EventDetails = CreateEvent(
                    participantCount: 4,
                    maxParticipants: 10);

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    null);

                Assert.Multiple(() =>
                {
                    Assert.That(result.ParticipantCount, Is.EqualTo(4));
                    Assert.That(result.AvailableSpots, Is.EqualTo(6));
                    Assert.That(result.IsFullyBooked, Is.False);
                });
            }

            [Test]
            public async Task ReturnsFullyBookedWhenCapacityIsReached()
            {
                eventClient.EventDetails = CreateEvent(
                    participantCount: 10,
                    maxParticipants: 10);

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    null);

                Assert.Multiple(() =>
                {
                    Assert.That(result.ParticipantCount, Is.EqualTo(10));
                    Assert.That(result.AvailableSpots, Is.EqualTo(0));
                    Assert.That(result.IsFullyBooked, Is.True);
                });
            }

            [Test]
            public async Task AvailableSpotsCannotBeNegative()
            {
                eventClient.EventDetails = CreateEvent(
                    participantCount: 12,
                    maxParticipants: 10);

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    null);

                Assert.Multiple(() =>
                {
                    Assert.That(result.ParticipantCount, Is.EqualTo(12));
                    Assert.That(result.AvailableSpots, Is.EqualTo(0));
                    Assert.That(result.IsFullyBooked, Is.True);
                });
            }
        }

        [TestFixture]
        public class GivenEventStatus : TestContext
        {
            [TestCase(EventStatus.Active)]
            [TestCase(EventStatus.Cancelled)]
            public async Task ReturnsEventStatus(EventStatus status)
            {
                eventClient.EventDetails = CreateEvent(status: status);

                var result = await eventService.GetEventByIdAsync(
                    EventId,
                    null);

                Assert.That(result.Status, Is.EqualTo(status));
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
                            await eventService.GetEventByIdAsync(
                                EventId,
                                null));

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

    [TestFixture]
    public class GetJoinedEventsAsync
    {
        private FakeEventGrpcClient eventClient = null!;
        private EventService eventService = null!;

        [SetUp]
        public void SetUp()
        {
            eventClient = new FakeEventGrpcClient();
            eventService = new EventService(eventClient, new FakeUserRepository());
        }

        private static EventOverviewResponse CreateEvent(long id, DateTime dateTime, EventStatus status = EventStatus.Active) =>
            new(id, $"Event {id}", "Short description", "Aarhus", dateTime, status);

        [Test]
        public async Task PassesUserIdToGrpcClient()
        {
            await eventService.GetJoinedEventsAsync(42L);

            Assert.Multiple(() =>
            {
                Assert.That(eventClient.LastJoinedUserId, Is.EqualTo(42L));
                Assert.That(eventClient.GetJoinedCalls, Is.EqualTo(1));
                Assert.That(eventClient.GetManyCalls, Is.Zero);
            });
        }

        [Test]
        public async Task SortsUpcomingSoonestFirstAndPastMostRecentFirst()
        {
            var now = DateTime.Now;
            eventClient.JoinedEvents =
            [
                CreateEvent(1L, now.AddDays(-5)),
                CreateEvent(2L, now.AddDays(3)),
                CreateEvent(3L, now.AddDays(-1)),
                CreateEvent(4L, now.AddDays(1)),
                CreateEvent(5L, now.AddDays(2), EventStatus.Cancelled)
            ];

            var result = await eventService.GetJoinedEventsAsync(42L);

            Assert.Multiple(() =>
            {
                Assert.That(result.UpcomingEvents.Select(e => e.Id), Is.EqualTo(new[] { 4L, 5L, 2L }));
                Assert.That(result.PastEvents.Select(e => e.Id), Is.EqualTo(new[] { 3L, 1L }));
            });
        }

        [Test]
        public async Task ReturnsEmptyListsWhenUserHasNotJoinedAnyEvents()
        {
            var result = await eventService.GetJoinedEventsAsync(42L);

            Assert.Multiple(() =>
            {
                Assert.That(result.UpcomingEvents, Is.Empty);
                Assert.That(result.PastEvents, Is.Empty);
            });
        }

        [Test]
        public void PropagatesUnavailableEventServer()
        {
            var failure = new RpcException(new Status(StatusCode.Unavailable, "Event server down"));
            eventClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(async () => await eventService.GetJoinedEventsAsync(42L));

            Assert.That(exception, Is.SameAs(failure));
        }
    }

    [TestFixture]
    public class GetWaitingListEventsAsync
    {
        private FakeEventGrpcClient eventClient = null!;
        private EventService eventService = null!;

        [SetUp]
        public void SetUp()
        {
            eventClient = new FakeEventGrpcClient();
            eventService = new EventService(eventClient, new FakeUserRepository());
        }

        private static EventOverviewResponse CreateEvent(long id, DateTime dateTime) =>
            new(id, $"Event {id}", "Short description", "Aarhus", dateTime, EventStatus.Active);

        [Test]
        public async Task PassesUserIdToGrpcClient()
        {
            await eventService.GetWaitingListEventsAsync(42L);

            Assert.Multiple(() =>
            {
                Assert.That(eventClient.LastWaitingListUserId, Is.EqualTo(42L));
                Assert.That(eventClient.GetWaitingListCalls, Is.EqualTo(1));
                Assert.That(eventClient.GetJoinedCalls, Is.Zero);
            });
        }

        [Test]
        public async Task ReturnsOnlyUpcomingEventsSoonestFirst()
        {
            var now = DateTime.Now;
            eventClient.WaitingListEvents =
            [
                CreateEvent(1L, now.AddDays(3)),
                CreateEvent(2L, now.AddDays(-2)),
                CreateEvent(3L, now.AddDays(1))
            ];

            var result = await eventService.GetWaitingListEventsAsync(42L);

            Assert.That(result.Select(e => e.Id), Is.EqualTo(new[] { 3L, 1L }));
        }

        [Test]
        public async Task ReturnsEmptyListWhenUserIsNotOnAnyWaitingList()
        {
            var result = await eventService.GetWaitingListEventsAsync(42L);

            Assert.That(result, Is.Empty);
        }

        [Test]
        public void PropagatesUnavailableEventServer()
        {
            var failure = new RpcException(new Status(StatusCode.Unavailable, "Event server down"));
            eventClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(async () => await eventService.GetWaitingListEventsAsync(42L));

            Assert.That(exception, Is.SameAs(failure));
        }
    }

    [TestFixture]
    public class CreateEventAsync
    {
        private FakeEventGrpcClient eventClient = null!;
        private EventService eventService = null!;
        private CreateEventRequest request = null!;

        [SetUp]
        public void SetUp()
        {
            eventClient = new FakeEventGrpcClient();

            eventService = new EventService(
                eventClient,
                new FakeUserRepository());

            request = new CreateEventRequest
            {
                Title = "New event",
                ShortDescription = "Short description",
                LongDescription = "Long description",
                Location = "Aarhus",
                MaxParticipants = 20,
                DateTime = new DateTime(2030, 1, 1, 18, 0, 0),
                HostIds = [1L]
            };

            eventClient.CreateResponse = new EventResponse(
                Id: 17L,
                Title: request.Title,
                ShortDescription: request.ShortDescription,
                LongDescription: request.LongDescription,
                Location: request.Location,
                MaxParticipants: request.MaxParticipants,
                DateTime: request.DateTime,
                HostIds: [1L],
                Status: EventStatus.Active
            );
        }

        [Test]
        public async Task DelegatesRequestToGrpcClient()
        {
            await eventService.CreateEventAsync(request);

            Assert.Multiple(() =>
            {
                Assert.That(eventClient.LastCreateRequest,
                    Is.SameAs(request));

                Assert.That(eventClient.CreateCalls,
                    Is.EqualTo(1));
            });
        }

        [Test]
        public async Task ReturnsCreatedEvent()
        {
            var result = await eventService.CreateEventAsync(request);

            Assert.That(result,
                Is.SameAs(eventClient.CreateResponse));
        }

        [TestCase(StatusCode.InvalidArgument)]
        [TestCase(StatusCode.NotFound)]
        [TestCase(StatusCode.FailedPrecondition)]
        [TestCase(StatusCode.Unavailable)]
        public void PropagatesGrpcException(StatusCode statusCode)
        {
            var failure = new RpcException(
                new Status(statusCode, "EventServer failure"));

            eventClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(
                async () => await eventService.CreateEventAsync(request));

            Assert.That(exception, Is.SameAs(failure));
        }
    }
}