
using DTO.Event;
using Service;
using Tests_UserServer.Fakes;
using Entities;
using GrpcClient;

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
                List<ParticipantGrpcResponse>? waitingListUsers = null)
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
                    waitingListUsers ?? []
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
}
