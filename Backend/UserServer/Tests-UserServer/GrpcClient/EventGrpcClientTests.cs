
using Grpc.Core;
using GrpcClient;
using Tests_UserServer.Fakes;
using Proto = Kin.Events;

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
                long id)
            {
                return new Proto.EventOverviewResponse
                {
                    Id = id,
                    Title = $"Event {id}",
                    ShortDescription = "Short description",
                    Location = "Aarhus",
                    DateTime = "2030-01-01T12:00:00"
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
                        mapped.DateTime,
                        Is.EqualTo(
                            new DateTime(2030, 1, 1, 12, 0, 0)));
                });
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

                Assert.ThrowsAsync<FormatException>(
                    async () => await eventClient.GetManyAsync());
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

                var exception = Assert.ThrowsAsync<RpcException>(
                    async () => await eventClient.GetManyAsync());

                Assert.Multiple(() =>
                {
                    Assert.That(exception, Is.SameAs(failure));

                    Assert.That(
                        exception?.StatusCode,
                        Is.EqualTo(statusCode));
                });
            }
        }
    }
}
