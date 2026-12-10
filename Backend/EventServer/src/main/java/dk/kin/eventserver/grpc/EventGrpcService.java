package dk.kin.eventserver.grpc;

import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.ParticipationService;
import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import io.grpc.stub.StreamObserver;
import io.grpc.Status;
import jakarta.validation.ConstraintViolationException;
import lombok.extern.slf4j.Slf4j;
import org.springframework.grpc.server.service.GrpcService;

import java.time.LocalDateTime;
import java.time.format.DateTimeParseException;
import java.util.HashSet;
import java.util.List;
import java.util.stream.Collectors;
import java.util.stream.IntStream;

@Slf4j
@GrpcService
public class EventGrpcService extends EventServiceGrpc.EventServiceImplBase {

    private final EventService eventService;
    private final ParticipationService participationService;

    public EventGrpcService(EventService eventService, ParticipationService participationService) {
        this.eventService = eventService;
        this.participationService = participationService;
    }

    @Override
    public void createEvent(
            CreateEventRequest request,
            StreamObserver<EventResponse> responseObserver) {
        try {
            Event event = new Event();

            event.setTitle(request.getTitle());
            event.setShortDescription(request.getShortDescription());
            event.setLongDescription(request.getLongDescription());
            event.setLocation(request.getLocation());
            event.setMaxParticipants(request.getMaxParticipants());
            event.setDateTime(LocalDateTime.parse(request.getDateTime()));
            event.setHostIds(new HashSet<>(request.getHostIdsList()));

            Event created = eventService.createEvent(event);

            EventResponse eventResponse = EventResponse.newBuilder()
                    .setId(created.getId())
                    .setTitle(created.getTitle())
                    .setShortDescription(created.getShortDescription())
                    .setLongDescription(created.getLongDescription())
                    .setLocation(created.getLocation())
                    .setMaxParticipants(created.getMaxParticipants())
                    .setDateTime(created.getDateTime().toString())
                    .addAllHostIds(created.getHostIds())
                    .build();

            responseObserver.onNext(eventResponse);
            responseObserver.onCompleted();

        } catch (DateTimeParseException e) {
            log.debug("Event creation rejected: Invalid date format");

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription("Invalid date format")
                            .asRuntimeException()
            );

        } catch (ConstraintViolationException e) {
            String errors = e.getConstraintViolations().stream()
                    .map(violation ->
                            violation.getPropertyPath()
                                    + ": " + violation.getMessage())
                    .collect(Collectors.joining("; "));

            log.debug("Event creation rejected: Validation failed");

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(errors)
                            .asRuntimeException()
            );

        } catch (IllegalArgumentException e) {
            log.debug("Event creation rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (IllegalStateException e) {
            log.warn("Event creation failed: Invalid state", e);

            responseObserver.onError(
                    Status.FAILED_PRECONDITION
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while creating event", e);

            responseObserver.onError(
                    Status.INTERNAL
                            .withDescription("An unexpected error occurred")
                            .asRuntimeException()
            );
        }
    }

    @Override
    public void getManyEvents(
            GetManyEventsRequest request,
            StreamObserver<EventListResponse> responseObserver) {
        try {
            Long hostId = request.hasHostId()
                    ? request.getHostId()
                    : null;

            List<Event> events = eventService.getManyEvents(hostId);

            EventListResponse.Builder eventListResponseBuilder = EventListResponse.newBuilder();

            for (Event event : events) {
                EventOverviewResponse eventOverviewResponse = EventOverviewResponse.newBuilder()
                        .setId(event.getId())
                        .setTitle(event.getTitle())
                        .setShortDescription(event.getShortDescription())
                        .setLocation(event.getLocation())
                        .setDateTime(event.getDateTime().toString())
                        .build();

                eventListResponseBuilder.addEvents(eventOverviewResponse);
            }

            responseObserver.onNext(eventListResponseBuilder.build());
            responseObserver.onCompleted();

        } catch (Exception e) {
            log.error("Unexpected error while retrieving all events", e);

            responseObserver.onError(
                    Status.INTERNAL
                            .withDescription("An unexpected error occurred")
                            .asRuntimeException()
            );
        }
    }

    @Override
    public void getEventDetails(
            GetEventDetailsRequest request,
            StreamObserver<EventDetailsResponse> responseObserver) {
        try {
            Event event = eventService.getEventById(request.getEventId())
                    .orElseThrow(() -> new ResourceNotFoundException("Event not found."));

            List<Participates> signedUpUsers =
                    participationService.getParticipationsByStatus(
                            event.getId(), ParticipationStatus.SIGNED_UP);

            List<Participates> waitingListUsers =
                    participationService.getParticipationsByStatus(
                            event.getId(), ParticipationStatus.WAITING_LIST);

            EventDetailsResponse eventDetailsResponse = EventDetailsResponse.newBuilder()
                    .setEventId(event.getId())
                    .setTitle(event.getTitle())
                    .setShortDescription(event.getShortDescription())
                    .setLongDescription(event.getLongDescription())
                    .setLocation(event.getLocation())
                    .setMaxParticipants(event.getMaxParticipants())
                    .setDateTime(event.getDateTime().toString())
                    .addAllHostIds(event.getHostIds())
                    .setParticipantCount(signedUpUsers.size())
                    .addAllSignedUpUsers(toParticipantDetails(
                            signedUpUsers,
                            ParticipationStatus.SIGNED_UP))
                    .addAllWaitingListUsers(toParticipantDetails(
                            waitingListUsers,
                            ParticipationStatus.WAITING_LIST))
                    .build();

            responseObserver.onNext(eventDetailsResponse);
            responseObserver.onCompleted();
        } catch (ResourceNotFoundException e) {
            log.debug("Event details request failed: {}", e.getMessage());

            responseObserver.onError(
                    Status.NOT_FOUND
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while retrieving event details", e);

            responseObserver.onError(
                    Status.INTERNAL
                            .withDescription("An unexpected error occurred")
                            .asRuntimeException()
            );
        }
    }

    private List<ParticipantDetails> toParticipantDetails(
            List<Participates> participations,
            ParticipationStatus status) {

        return IntStream.range(0, participations.size())
                .mapToObj(i -> {
                    Participates participation = participations.get(i);

                    int placeOnWaitingList =
                            status == ParticipationStatus.WAITING_LIST ? i + 1 : 0;

                    return ParticipantDetails.newBuilder()
                            .setUserId(participation.getUserId())
                            .setSignupTime(participation.getSignupTime().toString())
                            .setPlaceOnWaitingList(placeOnWaitingList)
                            .build();
                })
                .toList();
    }
}
