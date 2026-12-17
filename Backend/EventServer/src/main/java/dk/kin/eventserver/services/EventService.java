package dk.kin.eventserver.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.EventField;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.specifications.EventSpecifications;
import jakarta.validation.ConstraintViolation;
import jakarta.validation.ConstraintViolationException;
import jakarta.validation.Validator;
import lombok.RequiredArgsConstructor;
import lombok.extern.slf4j.Slf4j;
import org.hibernate.Hibernate;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageRequest;
import org.springframework.data.domain.Pageable;
import org.springframework.data.domain.Sort;
import org.springframework.data.jpa.domain.Specification;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.time.LocalDateTime;
import java.time.ZoneId;
import java.util.Collections;
import java.util.List;
import java.util.Optional;
import java.util.Set;

@Slf4j
@Service
@RequiredArgsConstructor
public class EventService {

    private final EventRepository eventRepository;
    private final Validator validator;
    private final NotificationService notificationService;
    private final ParticipationService participationService;

    private static final Set<EventField> NOTIFIABLE_FIELDS = Set.of(
            EventField.TITLE,
            EventField.LOCATION,
            EventField.DATE_TIME,
            EventField.MAX_PARTICIPANTS
    );

    public Event createEvent(Event event) {
        Set<ConstraintViolation<Event>> violations = validator.validate(event);

        if (!violations.isEmpty()) {
            throw new ConstraintViolationException(violations);
        }

        if (!event.getDateTime().isAfter(LocalDateTime.now(ZoneId.of("Europe/Copenhagen")))) {
            throw new IllegalArgumentException("Event date must be in the future");
        }

        Event savedEvent = eventRepository.save(event);

        log.info("Event created successfully. Event ID: {}", savedEvent.getId());

        return savedEvent;
    }

    public List<Event> getManyEvents(Long hostId) {
        if (hostId == null) {
            return eventRepository.findAll(EventSpecifications.active());
        }

        return eventRepository.findByHostIdsContaining(hostId);
    }

    public List<Event> getJoinedEvents(Long userId) {
        return eventRepository.findByParticipant(userId, ParticipationStatus.SIGNED_UP);
    }

    public List<Event> getWaitingListEvents(Long userId) {
        return eventRepository.findByParticipant(userId, ParticipationStatus.WAITING_LIST);
    }

    public Optional<Event> getEventById(Long eventId) {
        return eventRepository.findByIdWithHostIds(eventId);
    }

    @Transactional
    public Event updateEvent(Long eventId, Long userId, EventDetails details) {

        Event event = eventRepository.findByIdForUpdate(eventId)
                .orElseThrow(() -> new EventNotFoundException(eventId));

        validateHost(event, userId);

        event.ensureEditable();

        validateDetails(details);

        long participantCount = participationService.getParticipantCount(eventId);

        validateCapacity(details.maxParticipants(), participantCount);

        int previousCapacity = event.getMaxParticipants();

        Set<EventField> changedFields = event.updateDetails(details);

        if (details.maxParticipants() > previousCapacity) {
            participationService.promoteWaitingList(
                    event,
                    details.maxParticipants() - participantCount
            );
        }

        if (requiresNotification(changedFields)) {
            notificationService.notifyParticipants(
                    event,
                    NotificationType.EVENT_UPDATED,
                    userId
            );
        }

        return event;
    }

    @Transactional(readOnly = true)
    public Page<Event> browseEvents(
            int page,
            int size,
            Integer maxParticipants,
            LocalDateTime startsAfter,
            LocalDateTime startsBefore
    ) {
        Specification<Event> spec = EventSpecifications
                .upcoming(LocalDateTime.now(ZoneId.of("Europe/Copenhagen")))
                .and(EventSpecifications.active());

        if (maxParticipants != null) {
            spec = spec.and(EventSpecifications.maxParticipants(maxParticipants));
        }

        if (startsAfter != null) {
            spec = spec.and(EventSpecifications.startsAfter(startsAfter));
        }

        if (startsBefore != null) {
            spec = spec.and(EventSpecifications.startsBefore(startsBefore));
        }

        Pageable pageable = PageRequest.of(
                page,
                size,
                Sort.by("dateTime").ascending()
                        .and(Sort.by("id").ascending())
        );

        Page<Event> events = eventRepository.findAll(spec, pageable);

        events.forEach(Event::initializeHostIds);

        return events;
    }

    @Transactional
    public Event cancelEvent(Long eventId, Long userId) {
        Event event = eventRepository.findByIdForUpdate(eventId)
                .orElseThrow(() -> new EventNotFoundException(eventId));

        if (!event.getHostIds().contains(userId)) {
            throw new ForbiddenOperationException("Only event hosts can cancel an event");
        }

        event.cancel();

        notificationService.notifyParticipants(event, NotificationType.EVENT_CANCELLED, userId);

        log.info("Event cancelled. Event ID: {}, User ID: {}", eventId, userId);

        return event;
    }

    private void validateHost(Event event, Long userId) {
        if (!event.getHostIds().contains(userId)) {
            throw new ForbiddenOperationException("Only event hosts can edit an event");
        }
    }

    private void validateDetails(EventDetails details) {
        Set<ConstraintViolation<EventDetails>> violations =
                validator.validate(details);

        if (!violations.isEmpty()) {
            throw new ConstraintViolationException(violations);
        }

        if (!details.dateTime().isAfter(LocalDateTime.now(ZoneId.of("Europe/Copenhagen")))) {
            throw new IllegalArgumentException("Event date must be in the future");
        }
    }

    private void validateCapacity(
            int requestedCapacity,
            long participantCount) {

        if (requestedCapacity < participantCount) {
            throw new IllegalStateException("Capacity cannot be lower than the number of registered participants");
        }
    }

    private boolean requiresNotification(Set<EventField> changedFields) {
        return !Collections.disjoint(changedFields, NOTIFIABLE_FIELDS);
    }
}
