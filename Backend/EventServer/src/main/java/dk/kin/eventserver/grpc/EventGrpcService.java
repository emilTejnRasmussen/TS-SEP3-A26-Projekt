package dk.kin.eventserver.grpc;

import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.entities.Event;
import io.grpc.stub.StreamObserver;
import io.grpc.Status;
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

            if (startsAfter != null && startsBefore != null && !startsBefore.isAfter(startsAfter)) {
                throw new IllegalArgumentException("Starts before must be later than starts after");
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

    private void validateBrowseRequest(BrowseEventsRequest request) {
        if (request.getPage() < 0) {
            throw new IllegalArgumentException("Page must not be negative");
        }

        if (request.getSize() < 1 || request.getSize() > 100) {
            throw new IllegalArgumentException("Page size must be between 1 and 100");
        }

        if (request.hasMaxParticipants() && request.getMaxParticipants() < 1) {
            throw new IllegalArgumentException("Maximum participants must be positive");
        }
    }

    private EventBrowseItem toBrowseItem(Event event) {
        return EventBrowseItem.newBuilder()
                .setId(event.getId())
                .setTitle(event.getTitle())
                .setShortDescription(event.getShortDescription())
                .setDateTime(event.getDateTime().toString())

                // TODO: Map safe location from Create Event #5
                // TODO: Map primary host ID from Create Event #5
                // TODO: Calculate available spots from Join Event #8

                .build();
    }
}
