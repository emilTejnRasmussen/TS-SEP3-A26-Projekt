using Grpc.Core;
using Proto = Kin.Events;

namespace Tests_UserServer.Fakes;

public class FakeEventServiceClient
    : Proto.EventService.EventServiceClient
{
    public Proto.GetManyEventsRequest? LastRequest { get; private set; }
    public int GetManyCalls { get; private set; }
    public Proto.EventListResponse Response { get; set; } = new();

    public Proto.BrowseEventsRequest? LastBrowseRequest { get; private set; }
    public int BrowseCalls { get; private set; }
    public Proto.BrowseEventsResponse BrowseResponse { get; set; } = new();

    public Exception? Failure { get; set; }

    public override AsyncUnaryCall<Proto.EventListResponse>
        GetManyEventsAsync(
            Proto.GetManyEventsRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastRequest = request.Clone();
        GetManyCalls++;

        var responseTask = Failure is null
            ? Task.FromResult(Response)
            : Task.FromException<Proto.EventListResponse>(Failure);

        return new AsyncUnaryCall<Proto.EventListResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }

    public override AsyncUnaryCall<Proto.BrowseEventsResponse>
        BrowseEventsAsync(
            Proto.BrowseEventsRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastBrowseRequest = request.Clone();
        BrowseCalls++;

        var responseTask = Failure is null
            ? Task.FromResult(BrowseResponse)
            : Task.FromException<Proto.BrowseEventsResponse>(Failure);

        return new AsyncUnaryCall<Proto.BrowseEventsResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }
}