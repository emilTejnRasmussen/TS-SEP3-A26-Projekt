package dk.kin.eventserver.grpc;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.ParticipationService;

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
import java.util.function.Function;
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
    public void getJoinedEvents(
            GetJoinedEventsRequest request,
            StreamObserver<EventListResponse> responseObserver) {
        sendUserEvents(
                request.getUserId(),
                eventService::getJoinedEvents,
                "joined events",
                responseObserver);
    }

    @Override
    public void getWaitingListEvents(
            GetWaitingListEventsRequest request,
            StreamObserver<EventListResponse> responseObserver) {
        sendUserEvents(
                request.getUserId(),
                eventService::getWaitingListEvents,
                "waiting list events",
                responseObserver);
    }

    private void sendUserEvents(
            long userId,
            Function<Long, List<Event>> loadEvents,
            String description,
            StreamObserver<EventListResponse> responseObserver) {
        try {
            if (userId <= 0) {
                throw new IllegalArgumentException("User ID must be positive");
            }

            List<Event> events = loadEvents.apply(userId);

            EventListResponse.Builder response = EventListResponse.newBuilder();

            for (Event event : events) {
                response.addEvents(toEventOverviewResponse(event));
            }

            responseObserver.onNext(response.build());
            responseObserver.onCompleted();

        } catch (IllegalArgumentException e) {
            log.debug("Request for {} rejected: {}", description, e.getMessage());

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while retrieving {}", description, e);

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
                    .setStatus(toGrpcStatus(event.getStatus()))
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

    @Override
    public void updateEvent(
            UpdateEventRequest request,
            StreamObserver<EventResponse> responseObserver) {

        try {
            validateUpdateRequest(request);

            EventDetails details = new EventDetails(
                    request.getTitle(),
                    request.getShortDescription(),
                    request.getLongDescription(),
                    request.getLocation(),
                    request.getMaxParticipants(),
                    LocalDateTime.parse(request.getDateTime())
            );

            Event event = eventService.updateEvent(
                    request.getEventId(),
                    request.getUserId(),
                    details
            );

            responseObserver.onNext(toEventResponse(event));
            responseObserver.onCompleted();

        } catch (DateTimeParseException e) {
            log.debug("Event update rejected: Invalid date format");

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

            log.debug("Event update rejected: Validation failed");

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(errors)
                            .asRuntimeException()
            );

        } catch (IllegalArgumentException e) {
            log.debug("Event update rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.INVALID_ARGUMENT
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (EventNotFoundException e) {
            log.debug("Event update rejected: Event not found");

            responseObserver.onError(
                    Status.NOT_FOUND
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (ForbiddenOperationException e) {
            log.debug("Event update rejected: User is not a host");

            responseObserver.onError(
                    Status.PERMISSION_DENIED
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (IllegalStateException e) {
            log.debug("Event update rejected: {}", e.getMessage());

            responseObserver.onError(
                    Status.FAILED_PRECONDITION
                            .withDescription(e.getMessage())
                            .asRuntimeException()
            );

        } catch (Exception e) {
            log.error("Unexpected error while updating event", e);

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

    private void validateUpdateRequest(UpdateEventRequest request) {
        if (request.getEventId() <= 0) {
            throw new IllegalArgumentException("Event ID must be positive");
        }

        if (request.getUserId() <= 0) {
            throw new IllegalArgumentException("User ID must be positive");
        }
    }

    private EventBrowseItem toBrowseItem(Event event) {
        long participantCount = participationService.getParticipantCount(event.getId());

        int availableSpots = (int) Math.max(0, event.getMaxParticipants() - participantCount);

        return EventBrowseItem.newBuilder()
                .setId(event.getId())
                .setTitle(event.getTitle())
                .setShortDescription(event.getShortDescription())
                .setDateTime(event.getDateTime().toString())
                .addAllHostIds(event.getHostIds())
                .setStatus(toGrpcStatus(event.getStatus()))
                .setLocation(event.getLocation())
                .setAvailableSpots(availableSpots)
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
            case ACTIVE -> EventStatus.EVENT_STATUS_ACTIVE;
            case CANCELLED -> EventStatus.EVENT_STATUS_CANCELLED;
        };
    }
}