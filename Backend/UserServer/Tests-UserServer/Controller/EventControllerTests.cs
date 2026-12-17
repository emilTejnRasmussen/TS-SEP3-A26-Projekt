using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DTO.Event;
using Grpc.Core;
using Microsoft.AspNetCore.Authorization;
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
public class UpdateEvent
{
    private FakeEventService eventService = null!;
    private EventsController controller = null!;
    private UpdateEventRequest request = null!;

    [SetUp]
    public void SetUp()
    {
        eventService = new FakeEventService();
        controller = new EventsController(eventService);

        request = new UpdateEventRequest
        {
            Title = "Updated event",
            ShortDescription = "Short description",
            LongDescription = "Long description",
            Location = "Aarhus",
            MaxParticipants = 20,
            DateTime = new DateTime(2030, 1, 1, 18, 0, 0)
        };

        eventService.UpdateResponse = new EventResponse(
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

    private void AuthenticateUser(long userId)
    {
        var claims = new[]
        {
            new Claim(
                JwtRegisteredClaimNames.Sub,
                userId.ToString(CultureInfo.InvariantCulture))
        };

        var identity = new ClaimsIdentity(claims, "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };
    }

    [TestCase(17L, 1L)]
    [TestCase(42L, 2L)]
    public async Task PassesAuthenticatedUserIdToService(
        long eventId,
        long userId)
    {
        AuthenticateUser(userId);

        await controller.UpdateEvent(eventId, request);

        Assert.Multiple(() =>
        {
            Assert.That(eventService.LastUpdatedEventId,
                Is.EqualTo(eventId));

            Assert.That(eventService.LastUpdatingUserId,
                Is.EqualTo(userId));

            Assert.That(eventService.LastUpdateRequest,
                Is.SameAs(request));

            Assert.That(eventService.UpdateCalls,
                Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ReturnsOkWithUpdatedEvent()
    {
        AuthenticateUser(1L);

        var result = await controller.UpdateEvent(17L, request);

        Assert.That(result, Is.TypeOf<OkObjectResult>());

        var response = (OkObjectResult)result;

        Assert.Multiple(() =>
        {
            Assert.That(response.StatusCode,
                Is.EqualTo(StatusCodes.Status200OK));

            Assert.That(response.Value,
                Is.SameAs(eventService.UpdateResponse));
        });
    }

    [TestCase(StatusCode.InvalidArgument)]
    [TestCase(StatusCode.NotFound)]
    [TestCase(StatusCode.PermissionDenied)]
    [TestCase(StatusCode.FailedPrecondition)]
    [TestCase(StatusCode.Unavailable)]
    public void PropagatesServiceFailure(StatusCode statusCode)
    {
        AuthenticateUser(1L);

        var failure = new RpcException(
            new Status(statusCode, "Event service failure"));

        eventService.Failure = failure;

        var exception = Assert.ThrowsAsync<RpcException>(
            async () => await controller.UpdateEvent(17L, request));

        Assert.That(exception, Is.SameAs(failure));
    }

    [Test]
    public void RequiresAuthorization()
    {
        var method = typeof(EventsController)
            .GetMethod(nameof(EventsController.UpdateEvent))!;

        Assert.That(
            method.IsDefined(typeof(AuthorizeAttribute), true),
            Is.True);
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
                    Assert.ThrowsAsync<InvalidOperationException>(async () => await controller.GetMany());

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }

    public class GetMyEvents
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

            protected void AuthenticateUser(long userId)
            {
                var claims = new[]
                {
                    new Claim(
                        JwtRegisteredClaimNames.Sub,
                        userId.ToString(CultureInfo.InvariantCulture))
                };

                var identity = new ClaimsIdentity(claims, "Test");

                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(identity)
                    }
                };
            }

            protected static EventOverviewResponse CreateEvent(
                long id,
                DateTime dateTime)
            {
                return new EventOverviewResponse(
                    id,
                    $"Event {id}",
                    "Short description",
                    "Aarhus",
                    dateTime,
                    EventStatus.Active
                );
            }
        }

        [TestFixture]
        public class GivenAuthenticatedUser : TestContext
        {
            [TestCase(1L)]
            [TestCase(42L)]
            [TestCase(long.MaxValue)]
            public async Task PassesAuthenticatedUserIdToService(
                long userId)
            {
                AuthenticateUser(userId);

                await controller.GetMyEvents();

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastRequestedUserId,
                        Is.EqualTo(userId));

                    Assert.That(
                        eventService.GetMyEventsCalls,
                        Is.EqualTo(1));

                    Assert.That(
                        eventService.GetManyCalls,
                        Is.Zero);
                });
            }
        }

        [TestFixture]
        public class GivenNoEvents : TestContext
        {
            [SetUp]
            public void SetUpUser()
            {
                AuthenticateUser(42L);
            }

            [Test]
            public async Task ReturnsOkWithTwoEmptyLists()
            {
                var result = await controller.GetMyEvents();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.That(
                    response.Value,
                    Is.TypeOf<MyEventsResponse>());

                var body = (MyEventsResponse)response.Value!;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        body.UpcomingEvents,
                        Is.Empty);

                    Assert.That(
                        body.PastEvents,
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
                AuthenticateUser(42L);

                eventService.MyEvents = new MyEventsResponse(
                    [
                        CreateEvent(
                            1L,
                            new DateTime(2030, 1, 2, 12, 0, 0))
                    ],
                    []
                );
            }

            [Test]
            public async Task ReturnsOkWithEvent()
            {
                var result = await controller.GetMyEvents();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.SameAs(eventService.MyEvents));
                });
            }
        }

        [TestFixture]
        public class GivenMultipleEvents : TestContext
        {
            [SetUp]
            public void SetUpEvents()
            {
                AuthenticateUser(42L);

                eventService.MyEvents = new MyEventsResponse(
                    [
                        CreateEvent(
                            1L,
                            new DateTime(2030, 1, 2, 12, 0, 0)),
                        CreateEvent(
                            2L,
                            new DateTime(2030, 1, 3, 12, 0, 0))
                    ],
                    [
                        CreateEvent(
                            3L,
                            new DateTime(2029, 12, 31, 12, 0, 0)),
                        CreateEvent(
                            4L,
                            new DateTime(2029, 12, 30, 12, 0, 0))
                    ]
                );
            }

            [Test]
            public async Task ReturnsOkWithBothCollections()
            {
                var result = await controller.GetMyEvents();

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(
                        response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(
                        response.Value,
                        Is.SameAs(eventService.MyEvents));
                });
            }
        }

        [TestFixture]
        public class GivenServiceFailure : TestContext
        {
            [SetUp]
            public void SetUpUser()
            {
                AuthenticateUser(42L);
            }

            [Test]
            public void PropagatesException()
            {
                var failure = new InvalidOperationException(
                    "Event service unavailable");

                eventService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(async () => await controller.GetMyEvents());

                Assert.That(exception, Is.SameAs(failure));
            }
        }

        [TestFixture]
        public class GivenInvalidUserIdentity : TestContext
        {
            [TestCase(0L)]
            [TestCase(-1L)]
            public void RejectsInvalidUserId(long userId)
            {
                AuthenticateUser(userId);

                Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await controller.GetMyEvents());

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.GetMyEventsCalls,
                        Is.Zero);

                    Assert.That(
                        eventService.GetManyCalls,
                        Is.Zero);
                });
            }
        }

        [TestFixture]
        public class CancelEvent
        {
            private FakeEventService eventService = null!;
            private EventsController controller = null!;

            [SetUp]
            public void SetUp()
            {
                eventService = new FakeEventService();
                controller = new EventsController(eventService);

                eventService.CancelResponse = new EventResponse(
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

            private void AuthenticateUser(long userId)
            {
                var claims = new[]
                {
                    new Claim(
                        JwtRegisteredClaimNames.Sub,
                        userId.ToString(CultureInfo.InvariantCulture))
                };

                var identity = new ClaimsIdentity(claims, "Test");

                controller.ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(identity)
                    }
                };
            }

            [TestCase(17L, 1L)]
            [TestCase(42L, 2L)]
            [TestCase(long.MaxValue, long.MaxValue)]
            public async Task PassesAuthenticatedUserIdToService(
                long eventId,
                long userId)
            {
                AuthenticateUser(userId);

                await controller.CancelEvent(eventId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastCancelledEventId,
                        Is.EqualTo(eventId));

                    Assert.That(
                        eventService.LastCancellingUserId,
                        Is.EqualTo(userId));

                    Assert.That(
                        eventService.CancelCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task ReturnsOkWithCancelledEvent()
            {
                AuthenticateUser(1L);

                var result = await controller.CancelEvent(17L);

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;
                var body = (EventResponse)response.Value!;

                Assert.Multiple(() =>
                {
                    Assert.That(response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(body,
                        Is.SameAs(eventService.CancelResponse));

                    Assert.That(body.Status,
                        Is.EqualTo(EventStatus.Cancelled));
                });
            }

            [TestCase(StatusCode.NotFound)]
            [TestCase(StatusCode.PermissionDenied)]
            [TestCase(StatusCode.FailedPrecondition)]
            [TestCase(StatusCode.Unavailable)]
            public void PropagatesServiceFailure(StatusCode statusCode)
            {
                AuthenticateUser(1L);

                var failure = new RpcException(
                    new Status(statusCode, "Event service failure"));

                eventService.Failure = failure;

                var exception = Assert.ThrowsAsync<RpcException>(async () => await controller.CancelEvent(17L));

                Assert.That(exception, Is.SameAs(failure));
            }

            [Test]
            public void RequiresAuthorization()
            {
                var method = typeof(EventsController)
                    .GetMethod(nameof(EventsController.CancelEvent))!;

                Assert.That(
                    method.IsDefined(typeof(AuthorizeAttribute), true),
                    Is.True);
            }
        }

        [TestFixture]
        public class BrowseEvents
        {
            private FakeEventService eventService = null!;
            private EventsController controller = null!;

            [SetUp]
            public void SetUp()
            {
                eventService = new FakeEventService();
                controller = new EventsController(eventService);
            }

            [Test]
            public async Task PassesRequestToService()
            {
                var request = new EventBrowseRequest
                {
                    Page = 1,
                    Size = 4,
                    MaxParticipants = 10
                };

                await controller.BrowseEvents(request);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        eventService.LastBrowseRequest,
                        Is.SameAs(request));

                    Assert.That(
                        eventService.BrowseCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task ReturnsOkWithResponse()
            {
                eventService.BrowseResponse = new EventBrowseResponse(
                    [
                        new EventBrowseItem(
                            1,
                            "Test event",
                            "Short description",
                            new DateTime(2030, 1, 1, 18, 0, 0),
                            "Aarhus",
                            [new HostResponse(1, "Emil")],
                            5,
                            EventStatus.Active,
                            1
                        )
                    ],
                    0, 20, 1, 1
                );

                var result = await controller.BrowseEvents(
                    new EventBrowseRequest());

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;

                Assert.Multiple(() =>
                {
                    Assert.That(response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(response.Value,
                        Is.SameAs(eventService.BrowseResponse));
                });
            }

            [Test]
            public async Task ReturnsOkWithEmptyEvents()
            {
                var result = await controller.BrowseEvents(
                    new EventBrowseRequest());

                Assert.That(result, Is.TypeOf<OkObjectResult>());

                var response = (OkObjectResult)result;
                var body = (EventBrowseResponse)response.Value!;

                Assert.Multiple(() =>
                {
                    Assert.That(response.StatusCode,
                        Is.EqualTo(StatusCodes.Status200OK));

                    Assert.That(body.Events, Is.Empty);
                });
            }

            [Test]
            public void PropagatesServiceFailure()
            {
                var failure = new InvalidOperationException(
                    "Event service failure");

                eventService.Failure = failure;

                var exception =
                    Assert.ThrowsAsync<InvalidOperationException>(async () => await controller.BrowseEvents(
                        new EventBrowseRequest()));

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }

    [TestFixture]
    public class GetJoinedEvents
    {
        private FakeEventService eventService = null!;
        private EventsController controller = null!;

        [SetUp]
        public void SetUp()
        {
            eventService = new FakeEventService();
            controller = new EventsController(eventService);
        }

        private void AuthenticateUser(long userId)
        {
            var identity = new ClaimsIdentity(
                [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture))],
                "Test");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            };
        }

        [TestCase(1L)]
        [TestCase(42L)]
        [TestCase(long.MaxValue)]
        public async Task PassesAuthenticatedUserIdToService(long userId)
        {
            AuthenticateUser(userId);

            await controller.GetJoinedEvents();

            Assert.Multiple(() =>
            {
                Assert.That(eventService.LastJoinedUserId, Is.EqualTo(userId));
                Assert.That(eventService.GetJoinedEventsCalls, Is.EqualTo(1));
                Assert.That(eventService.GetMyEventsCalls, Is.Zero);
            });
        }

        [Test]
        public async Task ReturnsOkWithJoinedEvents()
        {
            AuthenticateUser(42L);
            eventService.JoinedEvents = new MyEventsResponse(
                [new EventOverviewResponse(1L, "Event 1", "Short description", "Aarhus",
                    new DateTime(2030, 1, 2, 12, 0, 0), EventStatus.Active)],
                []);

            var result = await controller.GetJoinedEvents();

            Assert.That(result, Is.TypeOf<OkObjectResult>());
            var response = (OkObjectResult)result;
            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
                Assert.That(response.Value, Is.SameAs(eventService.JoinedEvents));
            });
        }

        [Test]
        public async Task ReturnsOkWithEmptyListsWhenUserHasNotJoinedAnyEvents()
        {
            AuthenticateUser(42L);

            var result = await controller.GetJoinedEvents();

            var body = (MyEventsResponse)((OkObjectResult)result).Value!;
            Assert.Multiple(() =>
            {
                Assert.That(body.UpcomingEvents, Is.Empty);
                Assert.That(body.PastEvents, Is.Empty);
            });
        }

        [TestCase(0L)]
        [TestCase(-1L)]
        public void RejectsInvalidUserId(long userId)
        {
            AuthenticateUser(userId);

            Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await controller.GetJoinedEvents());
            Assert.That(eventService.GetJoinedEventsCalls, Is.Zero);
        }

        [Test]
        public void PropagatesUnavailableEventServer()
        {
            AuthenticateUser(42L);
            var failure = new RpcException(new Status(StatusCode.Unavailable, "Event server down"));
            eventService.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(async () => await controller.GetJoinedEvents());

            Assert.That(exception, Is.SameAs(failure));
        }

        [Test]
        public void RequiresAuthorization()
        {
            var method = typeof(EventsController).GetMethod(nameof(EventsController.GetJoinedEvents))!;

            Assert.That(method.IsDefined(typeof(AuthorizeAttribute), true), Is.True);
        }
    }

    [TestFixture]
    public class GetWaitingListEvents
    {
        private FakeEventService eventService = null!;
        private EventsController controller = null!;

        [SetUp]
        public void SetUp()
        {
            eventService = new FakeEventService();
            controller = new EventsController(eventService);
        }

        private void AuthenticateUser(long userId)
        {
            var identity = new ClaimsIdentity(
                [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture))],
                "Test");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
            };
        }

        [Test]
        public async Task PassesAuthenticatedUserIdToService()
        {
            AuthenticateUser(42L);

            await controller.GetWaitingListEvents();

            Assert.Multiple(() =>
            {
                Assert.That(eventService.LastWaitingListUserId, Is.EqualTo(42L));
                Assert.That(eventService.GetWaitingListEventsCalls, Is.EqualTo(1));
                Assert.That(eventService.GetJoinedEventsCalls, Is.Zero);
            });
        }

        [Test]
        public async Task ReturnsOkWithWaitingListEvents()
        {
            AuthenticateUser(42L);
            eventService.WaitingListEvents =
            [
                new EventOverviewResponse(1L, "Event 1", "Short description", "Aarhus",
                    new DateTime(2030, 1, 2, 12, 0, 0), EventStatus.Active)
            ];

            var result = await controller.GetWaitingListEvents();

            Assert.That(result, Is.TypeOf<OkObjectResult>());
            Assert.That(((OkObjectResult)result).Value, Is.SameAs(eventService.WaitingListEvents));
        }

        [TestCase(0L)]
        [TestCase(-1L)]
        public void RejectsInvalidUserId(long userId)
        {
            AuthenticateUser(userId);

            Assert.ThrowsAsync<UnauthorizedAccessException>(async () => await controller.GetWaitingListEvents());
            Assert.That(eventService.GetWaitingListEventsCalls, Is.Zero);
        }

        [Test]
        public void RequiresAuthorization()
        {
            var method = typeof(EventsController).GetMethod(nameof(EventsController.GetWaitingListEvents))!;

            Assert.That(method.IsDefined(typeof(AuthorizeAttribute), true), Is.True);
        }
    }

    [TestFixture]
    public class AddEvent
    {
        private FakeEventService eventService = null!;
        private EventsController controller = null!;
        private CreateEventRequest request = null!;

        [SetUp]
        public void SetUp()
        {
            eventService = new FakeEventService();
            controller = new EventsController(eventService);

            request = new CreateEventRequest
            {
                Title = "New event",
                ShortDescription = "Short description",
                LongDescription = "Long description",
                Location = "Aarhus",
                MaxParticipants = 20,
                DateTime = new DateTime(2030, 1, 1, 18, 0, 0)
            };

            eventService.CreateResponse = new EventResponse(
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

        private void AuthenticateUser(long userId)
        {
            var claims = new[]
            {
                new Claim(
                    JwtRegisteredClaimNames.Sub,
                    userId.ToString(CultureInfo.InvariantCulture))
            };

            var identity = new ClaimsIdentity(claims, "Test");

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };
        }

        [TestCase(1L)]
        [TestCase(42L)]
        public async Task PassesRequestWithAuthenticatedUserAsHostToService(
            long userId)
        {
            AuthenticateUser(userId);

            await controller.AddEvent(request);

            Assert.Multiple(() =>
            {
                Assert.That(eventService.LastCreateRequest,
                    Is.SameAs(request));

                Assert.That(eventService.LastCreateRequest!.HostIds,
                    Is.EqualTo(new[] { userId }));

                Assert.That(eventService.CreateCalls,
                    Is.EqualTo(1));
            });
        }

        [Test]
        public async Task ReplacesHostIdsFromRequestBody()
        {
            AuthenticateUser(1L);
            request.HostIds = [999L, 1000L];

            await controller.AddEvent(request);

            Assert.That(eventService.LastCreateRequest!.HostIds,
                Is.EqualTo(new[] { 1L }));
        }

        [Test]
        public async Task ReturnsCreatedWithEvent()
        {
            AuthenticateUser(1L);

            var result = await controller.AddEvent(request);

            Assert.That(result, Is.TypeOf<ObjectResult>());

            var response = (ObjectResult)result;

            Assert.Multiple(() =>
            {
                Assert.That(response.StatusCode,
                    Is.EqualTo(StatusCodes.Status201Created));

                Assert.That(response.Value,
                    Is.SameAs(eventService.CreateResponse));
            });
        }

        [TestCase(StatusCode.InvalidArgument)]
        [TestCase(StatusCode.NotFound)]
        [TestCase(StatusCode.FailedPrecondition)]
        [TestCase(StatusCode.Unavailable)]
        public void PropagatesServiceFailure(StatusCode statusCode)
        {
            AuthenticateUser(1L);

            var failure = new RpcException(
                new Status(statusCode, "Event service failure"));

            eventService.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(
                async () => await controller.AddEvent(request));

            Assert.That(exception, Is.SameAs(failure));
        }

        [Test]
        public void RequiresAuthorization()
        {
            var method = typeof(EventsController)
                .GetMethod(nameof(EventsController.AddEvent))!;

            Assert.That(
                method.IsDefined(typeof(AuthorizeAttribute), true),
                Is.True);
        }
    }
}