using Grpc.Core;
using GrpcClient;
using Tests_UserServer.Fakes;
using Proto = Kin.Events;
using DTO.Event;

namespace Tests_UserServer.GrpcClient;

public class EventGrpcClientTests
{
    public class GetManyAsync
    {
        public abstract class TestContext
        {
            protected FakeEventServiceClient grpcClient = null!;
            protected EventGrpcClient eventClient = null!;

            [SetUp]
            public void SetUp()
            {
                grpcClient = new FakeEventServiceClient();
                eventClient = new EventGrpcClient(grpcClient);
            }

            protected static Proto.EventOverviewResponse CreateEvent(
                long id,
                Proto.EventStatus status = Proto.EventStatus.Active)
            {
                return new Proto.EventOverviewResponse
                {
                    Id = id,
                    Title = $"Event {id}",
                    ShortDescription = "Short description",
                    Location = "Aarhus",
                    DateTime = "2030-01-01T12:00:00",
                    Status = status
                };
            }
        }

        [TestFixture]
        public class GivenNoHostId : TestContext
        {
            [Test]
            public async Task DoesNotSetHostIdInRequest()
            {
                await eventClient.GetManyAsync();

                Assert.Multiple(() =>
                {
                    Assert.That(
                        grpcClient.LastRequest?.HasHostId,
                        Is.False);

                    Assert.That(
                        grpcClient.GetManyCalls,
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
            public async Task SetsHostIdInRequest(long hostId)
            {
                await eventClient.GetManyAsync(hostId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        grpcClient.LastRequest?.HasHostId,
                        Is.True);

                    Assert.That(
                        grpcClient.LastRequest?.HostId,
                        Is.EqualTo(hostId));

                    Assert.That(
                        grpcClient.GetManyCalls,
                        Is.EqualTo(1));
                });
            }
        }

        [TestFixture]
        public class GivenExplicitZeroHostId : TestContext
        {
            [Test]
            public async Task DistinguishesZeroFromAbsentHostId()
            {
                await eventClient.GetManyAsync(0L);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        grpcClient.LastRequest?.HasHostId,
                        Is.True);

                    Assert.That(
                        grpcClient.LastRequest?.HostId,
                        Is.Zero);
                });
            }
        }

        [TestFixture]
        public class GivenEmptyResponse : TestContext
        {
            [Test]
            public async Task ReturnsEmptyList()
            {
                var result = await eventClient.GetManyAsync();

                Assert.That(result, Is.Empty);
            }
        }

        [TestFixture]
        public class GivenOneEvent : TestContext
        {
            private Proto.EventOverviewResponse source = null!;

            [SetUp]
            public void SetUpResponse()
            {
                source = CreateEvent(1L);
                grpcClient.Response.Events.Add(source);
            }

            [Test]
            public async Task ReturnsExactlyOneEvent()
            {
                var result = await eventClient.GetManyAsync();

                Assert.That(result, Has.Count.EqualTo(1));
            }

            [Test]
            public async Task MapsCancelledEventStatus()
            {
                source.Status = Proto.EventStatus.Cancelled;

                var result = await eventClient.GetManyAsync(1L);

                Assert.That(
                    result.Single().Status,
                    Is.EqualTo(EventStatus.Cancelled));
            }
            
            [Test]
            public async Task MapsAllEventProperties()
            {
                var result = await eventClient.GetManyAsync();
                var mapped = result.Single();

                Assert.Multiple(() =>
                {
                    Assert.That(
                        mapped.Id,
                        Is.EqualTo(source.Id));

                    Assert.That(
                        mapped.Title,
                        Is.EqualTo(source.Title));

                    Assert.That(
                        mapped.ShortDescription,
                        Is.EqualTo(source.ShortDescription));

                    Assert.That(
                        mapped.Location,
                        Is.EqualTo(source.Location));
                    
                    Assert.That(
                        mapped.Status,
                        Is.EqualTo(EventStatus.Active));

                    Assert.That(
                        mapped.DateTime,
                        Is.EqualTo(
                            new DateTime(2030, 1, 1, 12, 0, 0)));
                });
            }
        }
        
        [TestFixture]
public class UpdateEventAsync
{
    private FakeEventServiceClient grpcClient = null!;
    private EventGrpcClient eventClient = null!;
    private UpdateEventRequest request = null!;

    [SetUp]
    public void SetUp()
    {
        grpcClient = new FakeEventServiceClient();
        eventClient = new EventGrpcClient(grpcClient);

        request = new UpdateEventRequest
        {
            Title = "Updated event",
            ShortDescription = "Updated short description",
            LongDescription = "Updated long description",
            Location = "Aarhus",
            MaxParticipants = 20,
            DateTime = new DateTime(2030, 1, 1, 18, 0, 0)
        };

        grpcClient.UpdateResponse = new Proto.EventResponse
        {
            Id = 17L,
            Title = request.Title,
            ShortDescription = request.ShortDescription,
            LongDescription = request.LongDescription,
            Location = request.Location,
            MaxParticipants = request.MaxParticipants,
            DateTime = "2030-01-01T18:00:00",
            Status = Proto.EventStatus.Active
        };

        grpcClient.UpdateResponse.HostIds.AddRange(
            new long[] { 1L, 2L });
    }

    [Test]
    public async Task MapsRequestCorrectly()
    {
        await eventClient.UpdateEventAsync(17L, 1L, request);

        var sent = grpcClient.LastUpdateRequest!;

        Assert.Multiple(() =>
        {
            Assert.That(sent.EventId, Is.EqualTo(17L));
            Assert.That(sent.UserId, Is.EqualTo(1L));
            Assert.That(sent.Title, Is.EqualTo(request.Title));
            Assert.That(sent.ShortDescription,
                Is.EqualTo(request.ShortDescription));
            Assert.That(sent.LongDescription,
                Is.EqualTo(request.LongDescription));
            Assert.That(sent.Location, Is.EqualTo(request.Location));
            Assert.That(sent.MaxParticipants,
                Is.EqualTo(request.MaxParticipants));
            Assert.That(sent.DateTime,
                Is.EqualTo("2030-01-01T18:00:00"));
            Assert.That(grpcClient.UpdateCalls, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task MapsUpdatedEventResponse()
    {
        var result = await eventClient.UpdateEventAsync(
            17L, 1L, request);

        Assert.Multiple(() =>
        {
            Assert.That(result.Id, Is.EqualTo(17L));
            Assert.That(result.Title, Is.EqualTo(request.Title));
            Assert.That(result.ShortDescription,
                Is.EqualTo(request.ShortDescription));
            Assert.That(result.LongDescription,
                Is.EqualTo(request.LongDescription));
            Assert.That(result.Location, Is.EqualTo(request.Location));
            Assert.That(result.MaxParticipants,
                Is.EqualTo(request.MaxParticipants));
            Assert.That(result.DateTime, Is.EqualTo(request.DateTime));
            Assert.That(result.HostIds,
                Is.EquivalentTo(new long[] { 1L, 2L }));
            Assert.That(result.Status, Is.EqualTo(EventStatus.Active));
        });
    }

    [TestCase(StatusCode.InvalidArgument)]
    [TestCase(StatusCode.NotFound)]
    [TestCase(StatusCode.PermissionDenied)]
    [TestCase(StatusCode.FailedPrecondition)]
    [TestCase(StatusCode.Unavailable)]
    [TestCase(StatusCode.Internal)]
    public void PropagatesGrpcException(StatusCode statusCode)
    {
        var failure = new RpcException(
            new Status(statusCode, "EventServer failure"));

        grpcClient.Failure = failure;

        var exception = Assert.ThrowsAsync<RpcException>(
            async () => await eventClient.UpdateEventAsync(
                17L, 1L, request));

        Assert.That(exception, Is.SameAs(failure));
    }
}

        [TestFixture]
        public class GetEventByIdAsync
        {
            [TestCase(Proto.EventStatus.Active, EventStatus.Active)]
            [TestCase(Proto.EventStatus.Cancelled, EventStatus.Cancelled)]
            [TestCase(Proto.EventStatus.Unspecified, EventStatus.Unspecified)]
            public async Task MapsEventStatus(
                Proto.EventStatus protoStatus,
                EventStatus expectedStatus)
            {
                var grpcClient = new FakeEventServiceClient
                {
                    DetailsResponse = new Proto.EventDetailsResponse
                    {
                        EventId = 1,
                        DateTime = "2030-01-01T12:00:00",
                        Status = protoStatus
                    }
                };

                var eventClient = new EventGrpcClient(grpcClient);

                var result = await eventClient.GetEventByIdAsync(1);

                Assert.That(result.Status, Is.EqualTo(expectedStatus));
            }
        }

        [TestFixture]
        public class GivenMultipleEvents : TestContext
        {
            [SetUp]
            public void SetUpResponse()
            {
                grpcClient.Response.Events.AddRange(
                [
                    CreateEvent(1L),
                    CreateEvent(2L),
                    CreateEvent(3L)
                ]);
            }

            [Test]
            public async Task MapsAllEvents()
            {
                var result = await eventClient.GetManyAsync();

                Assert.That(
                    result.Select(e => e.Id),
                    Is.EqualTo(new long[] { 1L, 2L, 3L }));
            }

            [Test]
            public async Task PreservesIndividualEventProperties()
            {
                var result = await eventClient.GetManyAsync();

                Assert.That(
                    result.Select(e => e.Title),
                    Is.EqualTo(new[]
                    {
                        "Event 1",
                        "Event 2",
                        "Event 3"
                    }));
            }
        }

        [TestFixture]
        public class GivenInvalidResponse : TestContext
        {
            [Test]
            public void RejectsInvalidDateTime()
            {
                var invalidEvent = CreateEvent(1L);
                invalidEvent.DateTime = "invalid-date";

                grpcClient.Response.Events.Add(invalidEvent);

                Assert.ThrowsAsync<FormatException>(async () => await eventClient.GetManyAsync());
            }
        }

        [TestFixture]
        public class GivenGrpcFailure : TestContext
        {
            [TestCase(StatusCode.Unavailable)]
            [TestCase(StatusCode.Internal)]
            [TestCase(StatusCode.DeadlineExceeded)]
            public void PropagatesGrpcException(StatusCode statusCode)
            {
                var failure = new RpcException(
                    new Status(statusCode, "EventServer failure"));

                grpcClient.Failure = failure;

                var exception = Assert.ThrowsAsync<RpcException>(async () => await eventClient.GetManyAsync());

                Assert.Multiple(() =>
                {
                    Assert.That(exception, Is.SameAs(failure));

                    Assert.That(
                        exception?.StatusCode,
                        Is.EqualTo(statusCode));
                });
            }
        }

        [TestFixture]
        public class BrowseEventsAsync
        {
            private FakeEventServiceClient grpcClient = null!;
            private EventGrpcClient eventClient = null!;

            [SetUp]
            public void SetUp()
            {
                grpcClient = new FakeEventServiceClient();
                eventClient = new EventGrpcClient(grpcClient);
            }

            [Test]
            public async Task MapsPagination()
            {
                await eventClient.BrowseEventsAsync(
                    new EventBrowseRequest
                    {
                        Page = 2,
                        Size = 10
                    });

                Assert.Multiple(() =>
                {
                    Assert.That(
                        grpcClient.LastBrowseRequest!.Page,
                        Is.EqualTo(2));

                    Assert.That(
                        grpcClient.LastBrowseRequest.Size,
                        Is.EqualTo(10));

                    Assert.That(
                        grpcClient.BrowseCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task DoesNotSetAbsentFilters()
            {
                await eventClient.BrowseEventsAsync(
                    new EventBrowseRequest());

                var request = grpcClient.LastBrowseRequest!;

                Assert.Multiple(() =>
                {
                    Assert.That(request.HasMaxParticipants, Is.False);
                    Assert.That(request.HasStartsAfter, Is.False);
                    Assert.That(request.HasStartsBefore, Is.False);
                });
            }

            [Test]
            public async Task MapsOptionalFilters()
            {
                await eventClient.BrowseEventsAsync(
                    new EventBrowseRequest
                    {
                        MaxParticipants = 10,
                        StartsAfter = new DateTime(2030, 1, 1, 17, 0, 0),
                        StartsBefore = new DateTime(2030, 1, 2, 0, 0, 0)
                    });

                var request = grpcClient.LastBrowseRequest!;

                Assert.Multiple(() =>
                {
                    Assert.That(request.HasMaxParticipants, Is.True);
                    Assert.That(request.MaxParticipants, Is.EqualTo(10));

                    Assert.That(request.HasStartsAfter, Is.True);
                    Assert.That(request.StartsAfter,
                        Is.EqualTo("2030-01-01T17:00:00"));

                    Assert.That(request.HasStartsBefore, Is.True);
                    Assert.That(request.StartsBefore,
                        Is.EqualTo("2030-01-02T00:00:00"));
                });
            }

            [Test]
            public async Task ReturnsGrpcResponse()
            {
                grpcClient.BrowseResponse = new Proto.BrowseEventsResponse
                {
                    Page = 0,
                    Size = 20,
                    TotalElements = 0,
                    TotalPages = 0
                };

                var response = await eventClient.BrowseEventsAsync(
                    new EventBrowseRequest());

                Assert.That(response,
                    Is.SameAs(grpcClient.BrowseResponse));
            }

            [Test]
            public void PropagatesGrpcFailure()
            {
                var failure = new RpcException(
                    new Status(StatusCode.Unavailable, "Unavailable"));

                grpcClient.Failure = failure;

                var exception = Assert.ThrowsAsync<RpcException>(async () => await eventClient.BrowseEventsAsync(
                    new EventBrowseRequest()));

                Assert.That(exception, Is.SameAs(failure));
            }
        }
    }

    public class CancelEventAsync
    {
        public abstract class TestContext
        {
            protected FakeEventServiceClient grpcClient = null!;
            protected EventGrpcClient eventClient = null!;

            [SetUp]
            public void SetUp()
            {
                grpcClient = new FakeEventServiceClient();
                eventClient = new EventGrpcClient(grpcClient);

                grpcClient.CancelResponse = new Proto.EventResponse
                {
                    Id = 17L,
                    Title = "Test event",
                    ShortDescription = "Short description",
                    LongDescription = "Long description",
                    Location = "Aarhus",
                    MaxParticipants = 10,
                    DateTime = "2030-01-01T18:00:00",
                    Status = Proto.EventStatus.Cancelled
                };

                grpcClient.CancelResponse.HostIds.AddRange(
                    new long[] { 1L, 2L });
            }
        }

        [TestFixture]
        public class GivenValidRequest : TestContext
        {
            [TestCase(17L, 1L)]
            [TestCase(42L, 2L)]
            [TestCase(long.MaxValue, long.MaxValue)]
            public async Task MapsRequestCorrectly(
                long eventId,
                long userId)
            {
                await eventClient.CancelEventAsync(eventId, userId);

                Assert.Multiple(() =>
                {
                    Assert.That(
                        grpcClient.LastCancelRequest?.EventId,
                        Is.EqualTo(eventId));

                    Assert.That(
                        grpcClient.LastCancelRequest?.UserId,
                        Is.EqualTo(userId));

                    Assert.That(
                        grpcClient.CancelCalls,
                        Is.EqualTo(1));
                });
            }

            [Test]
            public async Task MapsAllEventProperties()
            {
                var source = grpcClient.CancelResponse;

                var result = await eventClient.CancelEventAsync(17L, 1L);

                Assert.Multiple(() =>
                {
                    Assert.That(result.Id, Is.EqualTo(source.Id));

                    Assert.That(result.Title, Is.EqualTo(source.Title));

                    Assert.That(result.ShortDescription, Is.EqualTo(source.ShortDescription));

                    Assert.That(result.LongDescription, Is.EqualTo(source.LongDescription));

                    Assert.That(result.Location, Is.EqualTo(source.Location));

                    Assert.That(result.MaxParticipants, Is.EqualTo(source.MaxParticipants));

                    Assert.That(result.DateTime,
                        Is.EqualTo(new DateTime(2030, 1, 1, 18, 0, 0)));

                    Assert.That(result.HostIds, Is.EquivalentTo(source.HostIds));

                    Assert.That(result.Status, Is.EqualTo(EventStatus.Cancelled));
                });
            }
        }

        [TestFixture]
        public class GivenGrpcFailure : TestContext
        {
            [TestCase(StatusCode.NotFound)]
            [TestCase(StatusCode.PermissionDenied)]
            [TestCase(StatusCode.FailedPrecondition)]
            [TestCase(StatusCode.InvalidArgument)]
            [TestCase(StatusCode.Unavailable)]
            [TestCase(StatusCode.Internal)]
            [TestCase(StatusCode.DeadlineExceeded)]
            public void PropagatesGrpcException(StatusCode statusCode)
            {
                var failure = new RpcException(new Status(statusCode, "EventServer failure"));

                grpcClient.Failure = failure;

                var exception = Assert.ThrowsAsync<RpcException>(async () => await eventClient.CancelEventAsync(17L, 1L));

                Assert.Multiple(() =>
                {
                    Assert.That(exception, Is.SameAs(failure));

                    Assert.That(exception?.StatusCode, Is.EqualTo(statusCode));
                });
            }
        }
    }

    [TestFixture]
    public class GetJoinedAsync
    {
        private FakeEventServiceClient grpcClient = null!;
        private EventGrpcClient eventClient = null!;

        [SetUp]
        public void SetUp()
        {
            grpcClient = new FakeEventServiceClient();
            eventClient = new EventGrpcClient(grpcClient);
        }

        [Test]
        public async Task SetsUserIdInRequest()
        {
            await eventClient.GetJoinedAsync(42L);

            Assert.That(grpcClient.LastJoinedRequest?.UserId, Is.EqualTo(42L));
        }

        [Test]
        public async Task MapsEvents()
        {
            grpcClient.Response = new Proto.EventListResponse
            {
                Events =
                {
                    new Proto.EventOverviewResponse
                    {
                        Id = 7,
                        Title = "Event 7",
                        ShortDescription = "Short description",
                        Location = "Aarhus",
                        DateTime = "2030-01-01T12:00:00",
                        Status = Proto.EventStatus.Cancelled
                    }
                }
            };

            var result = await eventClient.GetJoinedAsync(42L);

            Assert.That(result, Is.EqualTo(new[]
            {
                new EventOverviewResponse(7, "Event 7", "Short description", "Aarhus",
                    new DateTime(2030, 1, 1, 12, 0, 0), EventStatus.Cancelled)
            }));
        }

        [Test]
        public void PropagatesRpcException()
        {
            var failure = new RpcException(new Status(StatusCode.Unavailable, "Event server down"));
            grpcClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(async () => await eventClient.GetJoinedAsync(42L));

            Assert.That(exception, Is.SameAs(failure));
        }
    }

    [TestFixture]
    public class GetWaitingListAsync
    {
        private FakeEventServiceClient grpcClient = null!;
        private EventGrpcClient eventClient = null!;

        [SetUp]
        public void SetUp()
        {
            grpcClient = new FakeEventServiceClient();
            eventClient = new EventGrpcClient(grpcClient);
        }

        [Test]
        public async Task SetsUserIdInRequest()
        {
            await eventClient.GetWaitingListAsync(42L);

            Assert.Multiple(() =>
            {
                Assert.That(grpcClient.LastWaitingListRequest?.UserId, Is.EqualTo(42L));
                Assert.That(grpcClient.LastJoinedRequest, Is.Null);
            });
        }

        [Test]
        public async Task MapsEvents()
        {
            grpcClient.Response = new Proto.EventListResponse
            {
                Events =
                {
                    new Proto.EventOverviewResponse
                    {
                        Id = 9,
                        Title = "Event 9",
                        ShortDescription = "Short description",
                        Location = "Aarhus",
                        DateTime = "2030-01-01T12:00:00",
                        Status = Proto.EventStatus.Active
                    }
                }
            };

            var result = await eventClient.GetWaitingListAsync(42L);

            Assert.That(result, Is.EqualTo(new[]
            {
                new EventOverviewResponse(9, "Event 9", "Short description", "Aarhus",
                    new DateTime(2030, 1, 1, 12, 0, 0), EventStatus.Active)
            }));
        }

        [Test]
        public void PropagatesRpcException()
        {
            var failure = new RpcException(new Status(StatusCode.Unavailable, "Event server down"));
            grpcClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(async () => await eventClient.GetWaitingListAsync(42L));

            Assert.That(exception, Is.SameAs(failure));
        }
    }

    [TestFixture]
    public class CreateEventAsync
    {
        private FakeEventServiceClient grpcClient = null!;
        private EventGrpcClient eventClient = null!;
        private CreateEventRequest request = null!;

        [SetUp]
        public void SetUp()
        {
            grpcClient = new FakeEventServiceClient();
            eventClient = new EventGrpcClient(grpcClient);

            request = new CreateEventRequest
            {
                Title = "New event",
                ShortDescription = "Short description",
                LongDescription = "Long description",
                Location = "Aarhus",
                MaxParticipants = 20,
                DateTime = new DateTime(2030, 1, 1, 18, 30, 0),
                HostIds = [1L, 2L]
            };

            grpcClient.CreateResponse = new Proto.EventResponse
            {
                Id = 17L,
                Title = request.Title,
                ShortDescription = request.ShortDescription,
                LongDescription = request.LongDescription,
                Location = request.Location,
                MaxParticipants = request.MaxParticipants,
                DateTime = "2030-01-01T18:30:00",
                Status = Proto.EventStatus.Active
            };

            grpcClient.CreateResponse.HostIds.AddRange(
                new long[] { 1L, 2L });
        }

        [Test]
        public async Task MapsRequestCorrectly()
        {
            await eventClient.CreateEventAsync(request);

            var sent = grpcClient.LastCreateRequest!;

            Assert.Multiple(() =>
            {
                Assert.That(sent.Title, Is.EqualTo(request.Title));
                Assert.That(sent.ShortDescription,
                    Is.EqualTo(request.ShortDescription));
                Assert.That(sent.LongDescription,
                    Is.EqualTo(request.LongDescription));
                Assert.That(sent.Location, Is.EqualTo(request.Location));
                Assert.That(sent.MaxParticipants,
                    Is.EqualTo(request.MaxParticipants));
                Assert.That(sent.DateTime,
                    Is.EqualTo("2030-01-01T18:30:00"));
                Assert.That(sent.HostIds,
                    Is.EqualTo(new long[] { 1L, 2L }));
                Assert.That(grpcClient.CreateCalls, Is.EqualTo(1));
            });
        }

        [Test]
        public async Task SendsEmptyLongDescriptionWhenNoneIsGiven()
        {
            request.LongDescription = "";

            await eventClient.CreateEventAsync(request);

            Assert.That(grpcClient.LastCreateRequest!.LongDescription,
                Is.Empty);
        }

        [Test]
        public async Task MapsCreatedEventResponse()
        {
            var result = await eventClient.CreateEventAsync(request);

            Assert.Multiple(() =>
            {
                Assert.That(result.Id, Is.EqualTo(17L));
                Assert.That(result.Title, Is.EqualTo(request.Title));
                Assert.That(result.ShortDescription,
                    Is.EqualTo(request.ShortDescription));
                Assert.That(result.LongDescription,
                    Is.EqualTo(request.LongDescription));
                Assert.That(result.Location, Is.EqualTo(request.Location));
                Assert.That(result.MaxParticipants,
                    Is.EqualTo(request.MaxParticipants));
                Assert.That(result.DateTime, Is.EqualTo(request.DateTime));
                Assert.That(result.HostIds,
                    Is.EquivalentTo(new long[] { 1L, 2L }));
                Assert.That(result.Status, Is.EqualTo(EventStatus.Active));
            });
        }

        [TestCase(StatusCode.InvalidArgument)]
        [TestCase(StatusCode.NotFound)]
        [TestCase(StatusCode.FailedPrecondition)]
        [TestCase(StatusCode.Unavailable)]
        [TestCase(StatusCode.Internal)]
        public void PropagatesGrpcException(StatusCode statusCode)
        {
            var failure = new RpcException(
                new Status(statusCode, "EventServer failure"));

            grpcClient.Failure = failure;

            var exception = Assert.ThrowsAsync<RpcException>(
                async () => await eventClient.CreateEventAsync(request));

            Assert.That(exception, Is.SameAs(failure));
        }
    }
}