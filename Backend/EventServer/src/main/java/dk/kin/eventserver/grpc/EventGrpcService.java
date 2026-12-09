package dk.kin.eventserver.grpc;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.services.EventService;
import io.grpc.Status;
import io.grpc.stub.StreamObserver;
import jakarta.validation.ConstraintViolationException;
import lombok.extern.slf4j.Slf4j;
import org.springframework.data.domain.Page;
import org.springframework.grpc.server.service.GrpcService;

import java.time.LocalDateTime;
import java.time.format.DateTimeParseException;
import java.util.HashSet;
import java.util.List;
import java.util.stream.Collectors;

@Slf4j
@GrpcService
public class EventGrpcService extends EventServiceGrpc.EventServiceImplBase {

    private final EventService eventService;

    public EventGrpcService(EventService eventService) {
        this.eventService = eventService;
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

            responseObserver.onNext(toEventResponse(created));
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

            EventListResponse.Builder eventListResponseBuilder =
                    EventListResponse.newBuilder();

            for (Event event : events) {
                eventListResponseBuilder.addEvents(
                        toEventOverviewResponse(event)
                );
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
    public void browseEvents(
            BrowseEventsRequest request,
            StreamObserver<BrowseEventsResponse> responseObserver) {
        try {
            validateBrowseRequest(request);

            Integer maxParticipants = request.hasMaxParticipants()
                    ? request.getMaxParticipants()
                    : null;

            LocalDateTime startsAfter = request.hasStartsAfter()
                    ? LocalDateTime.parse(request.getStartsAfter())
                    : null;

            LocalDateTime startsBefore = request.hasStartsBefore()
                    ? LocalDateTime.parse(request.getStartsBefore())
                    : null;

            if (startsAfter != null && startsBefore != null
                    && !startsBefore.isAfter(startsAfter)) {
                throw new IllegalArgumentException(
                        "Starts before must be later than starts after");
            }

            Page<Event> events = eventService.browseEvents(
                    request.getPage(),
                    request.getSize(),
                    maxParticipants,
                    startsAfter,
                    startsBefore
            );

            BrowseEventsResponse.Builder response =
                    BrowseEventsResponse.newBuilder()
                            .setPage(events.getNumber())
                            .setSize(events.getSize())
                            .setTotalElements(events.getTotalElements())
                            .setTotalPages(events.getTotalPages());

            for (Event event : events.getContent()) {
                response.addEvents(toBrowseItem(event));
            }

            responseObserver.onNext(response.build());
            responseObserver.onCompleted();

        } catch (DateTimeParseException e) {
            log.debug("Event browsing rejected: Invalid date format");

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription("Invalid date format")
                            .asRuntimeException()
            );

        } catch (IllegalArgumentException e) {
            log.debug("Event browsing rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while browsing events", e);

            responseObserver.onError(
                    Status.INTERNAL
                            .withDescription("An unexpected error occurred")
                            .asRuntimeException()
            );
        }
    }

    @Override
    public void cancelEvent(
            CancelEventRequest request,
            StreamObserver<EventResponse> responseObserver) {
        try {
            validateCancelRequest(request);

            Event event = eventService.cancelEvent(
                    request.getEventId(),
                    request.getUserId()
            );

            responseObserver.onNext(toEventResponse(event));
            responseObserver.onCompleted();

        } catch (IllegalArgumentException e) {
            log.debug("Event cancellation rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (EventNotFoundException e) {
            log.debug("Event cancellation rejected: Event not found");

            responseObserver.onError(
                    Status.NOT_FOUND
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (ForbiddenOperationException e) {
            log.debug("Event cancellation rejected: User is not a host");

            responseObserver.onError(
                    Status.PERMISSION_DENIED
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (IllegalStateException e) {
            log.debug("Event cancellation rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.FAILED_PRECONDITION
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while cancelling event", e);

            responseObserver.onError(
                    Status.INTERNAL
                            .withDescription("An unexpected error occurred")
                            .asRuntimeException()
            );
        }
    }

    private void validateBrowseRequest(BrowseEventsRequest request) {
        if (request.getPage() < 0) {
            throw new IllegalArgumentException(
                    "Page must not be negative");
        }

        if (request.getSize() < 1 || request.getSize() > 100) {
            throw new IllegalArgumentException(
                    "Page size must be between 1 and 100");
        }

        if (request.hasMaxParticipants()
                && request.getMaxParticipants() < 1) {
            throw new IllegalArgumentException(
                    "Maximum participants must be positive");
        }
    }

    private void validateCancelRequest(CancelEventRequest request) {
        if (request.getEventId() <= 0) {
            throw new IllegalArgumentException(
                    "Event ID must be positive");
        }

        if (request.getUserId() <= 0) {
            throw new IllegalArgumentException(
                    "User ID must be positive");
        }
    }

    private EventBrowseItem toBrowseItem(Event event) {
        return EventBrowseItem.newBuilder()
                .setId(event.getId())
                .setTitle(event.getTitle())
                .setShortDescription(event.getShortDescription())
                .setDateTime(event.getDateTime().toString())
                .addAllHostIds(event.getHostIds())
                .setStatus(toGrpcStatus(event.getStatus()))

                // TODO: Map safe location
                // TODO: Map primary host ID
                // TODO: Calculate available spots

                .build();
    }

    private EventResponse toEventResponse(Event event) {
        return EventResponse.newBuilder()
                .setId(event.getId())
                .setTitle(event.getTitle())
                .setShortDescription(event.getShortDescription())
                .setLongDescription(event.getLongDescription() == null
                        ? "" : event.getLongDescription())
                .setLocation(event.getLocation())
                .setMaxParticipants(event.getMaxParticipants())
                .setDateTime(event.getDateTime().toString())
                .addAllHostIds(event.getHostIds())
                .setStatus(toGrpcStatus(event.getStatus()))
                .build();
    }

    private EventOverviewResponse toEventOverviewResponse(Event event) {
        return EventOverviewResponse.newBuilder()
                .setId(event.getId())
                .setTitle(event.getTitle())
                .setShortDescription(event.getShortDescription())
                .setLocation(event.getLocation())
                .setDateTime(event.getDateTime().toString())
                .setStatus(toGrpcStatus(event.getStatus()))
                .build();
    }

    private EventStatus toGrpcStatus(
            dk.kin.eventserver.entities.EventStatus status) {
        return switch (status) {
            case ACTIVE -> EventStatus.ACTIVE;
            case CANCELLED -> EventStatus.CANCELLED;
        };
    }
}