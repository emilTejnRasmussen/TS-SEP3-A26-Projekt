package dk.kin.eventserver.grpc;

import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.services.ParticipationService;
import io.grpc.Status;
import io.grpc.stub.StreamObserver;
import lombok.extern.slf4j.Slf4j;
import org.springframework.grpc.server.service.GrpcService;

@Slf4j
@GrpcService
public class ParticipationGrpcService
        extends ParticipationServiceGrpc.ParticipationServiceImplBase {

    private final ParticipationService participationService;

    public ParticipationGrpcService(ParticipationService participationService) {
        this.participationService = participationService;
    }

    // JOIN EVENT

    @Override
    public void joinEvent(
            JoinEventRequest request,
            StreamObserver<ParticipationResponse> responseStreamObserver) {
        try {
            ParticipationStatus status = participationService.joinEvent(
                    request.getEventId(),
                    request.getUserId()
            );

            int placeOnWaitingList = 0;

            if (status == ParticipationStatus.WAITING_LIST) {
                placeOnWaitingList = participationService.getPlaceOnWaitingList(
                        request.getEventId(),
                        request.getUserId()
                );
            }

            ParticipationResponse participationResponse =
                    ParticipationResponse.newBuilder()
                            .setEventId(request.getEventId())
                            .setUserId(request.getUserId())
                            .setStatus(toGrpcStatus(status))
                            .setPlaceOnWaitingList(placeOnWaitingList)
                            .build();

            responseStreamObserver.onNext(participationResponse);
            responseStreamObserver.onCompleted();

        } catch (Exception e) {
            handleException(e, responseStreamObserver, "joining event");
        }
    }

    // CANCEL PARTICIPATION

    @Override
    public void cancelParticipation(
            CancelParticipationRequest request,
            StreamObserver<ParticipationResponse> responseStreamObserver) {
        try {
            participationService.cancelParticipation(
                    request.getEventId(),
                    request.getUserId()
            );

            ParticipationResponse participationResponse =
                    ParticipationResponse.newBuilder()
                            .setEventId(request.getEventId())
                            .setUserId(request.getUserId())
                            .setStatus(
                                    dk.kin.eventserver.grpc.ParticipationStatus.CANCELLED
                            )
                            .build();

            responseStreamObserver.onNext(participationResponse);
            responseStreamObserver.onCompleted();

        } catch (Exception e) {
            handleException(e, responseStreamObserver, "cancelling participation");
        }
    }

    // EXCEPTION HANDLING

    private void handleException(
            Exception e,
            StreamObserver<?> responseStreamObserver,
            String operation) {

        Status status;

        if (e instanceof ResourceNotFoundException) {
            status = Status.NOT_FOUND
                    .withDescription(e.getMessage());

        } else if (e instanceof IllegalArgumentException ||
                e instanceof IllegalStateException) {
            status = Status.FAILED_PRECONDITION
                    .withDescription(e.getMessage());

        } else {
            log.error("Unexpected error while {}", operation, e);

            status = Status.INTERNAL
                    .withDescription("An unexpected error occurred");
        }

        responseStreamObserver.onError(status.asRuntimeException());
    }

    // ENUM CONVERSION

    private dk.kin.eventserver.grpc.ParticipationStatus toGrpcStatus(
            ParticipationStatus status) {

        return switch (status) {
            case SIGNED_UP ->
                    dk.kin.eventserver.grpc.ParticipationStatus.SIGNED_UP;
            case WAITING_LIST ->
                    dk.kin.eventserver.grpc.ParticipationStatus.WAITING_LIST;
            case CANCELLED ->
                    dk.kin.eventserver.grpc.ParticipationStatus.CANCELLED;
            case SHOWED_UP ->
                    dk.kin.eventserver.grpc.ParticipationStatus.SHOWED_UP;
            case NO_SHOW ->
                    dk.kin.eventserver.grpc.ParticipationStatus.NO_SHOW;
        };
    }
}