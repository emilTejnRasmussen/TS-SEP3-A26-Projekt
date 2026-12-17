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

    public Proto.CancelEventRequest? LastCancelRequest { get; private set; }

    public int CancelCalls { get; private set; }

    public Proto.EventResponse CancelResponse { get; set; } = new();

    public Proto.EventDetailsResponse DetailsResponse { get; set; } = new();

    public Proto.UpdateEventRequest? LastUpdateRequest { get; private set; }

    public int UpdateCalls { get; private set; }

    public Proto.EventResponse UpdateResponse { get; set; } = new();

    public Proto.CreateEventRequest? LastCreateRequest { get; private set; }

    public int CreateCalls { get; private set; }

    public Proto.EventResponse CreateResponse { get; set; } = new();

    public override AsyncUnaryCall<Proto.EventResponse>
        CreateEventAsync(
            Proto.CreateEventRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastCreateRequest = request.Clone();
        CreateCalls++;

        var responseTask = Failure is null
            ? Task.FromResult(CreateResponse)
            : Task.FromException<Proto.EventResponse>(Failure);

        return new AsyncUnaryCall<Proto.EventResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }

    public override AsyncUnaryCall<Proto.EventResponse>
        UpdateEventAsync(
            Proto.UpdateEventRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastUpdateRequest = request.Clone();
        UpdateCalls++;

        var responseTask = Failure is null
            ? Task.FromResult(UpdateResponse)
            : Task.FromException<Proto.EventResponse>(Failure);

        return new AsyncUnaryCall<Proto.EventResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }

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

    public Proto.GetJoinedEventsRequest? LastJoinedRequest { get; private set; }

    public override AsyncUnaryCall<Proto.EventListResponse>
        GetJoinedEventsAsync(
            Proto.GetJoinedEventsRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastJoinedRequest = request.Clone();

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

    public Proto.GetWaitingListEventsRequest? LastWaitingListRequest { get; private set; }

    public override AsyncUnaryCall<Proto.EventListResponse>
        GetWaitingListEventsAsync(
            Proto.GetWaitingListEventsRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastWaitingListRequest = request.Clone();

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

    public override AsyncUnaryCall<Proto.EventResponse>
        CancelEventAsync(
            Proto.CancelEventRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        LastCancelRequest = request.Clone();
        CancelCalls++;

        var responseTask = Failure is null
            ? Task.FromResult(CancelResponse)
            : Task.FromException<Proto.EventResponse>(Failure);

        return new AsyncUnaryCall<Proto.EventResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }

    public override AsyncUnaryCall<Proto.EventDetailsResponse>
        GetEventDetailsAsync(
            Proto.GetEventDetailsRequest request,
            Metadata? headers = null,
            DateTime? deadline = null,
            CancellationToken cancellationToken = default)
    {
        var responseTask = Failure is null
            ? Task.FromResult(DetailsResponse)
            : Task.FromException<Proto.EventDetailsResponse>(Failure);

        return new AsyncUnaryCall<Proto.EventDetailsResponse>(
            responseTask,
            Task.FromResult(new Metadata()),
            () => Status.DefaultSuccess,
            () => new Metadata(),
            () => { }
        );
    }
}