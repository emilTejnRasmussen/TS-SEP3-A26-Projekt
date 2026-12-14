package dk.kin.eventserver.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.specifications.EventSpecifications;
import jakarta.validation.ConstraintViolation;
import jakarta.validation.ConstraintViolationException;
import jakarta.validation.Validator;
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
import java.util.List;
import java.util.Optional;
import java.util.Set;

@Slf4j
@Service
public class EventService {

    private final EventRepository eventRepository;
    private final Validator validator;
    private final NotificationService notificationService;

    public EventService(
            EventRepository eventRepository,
            Validator validator,
            NotificationService notificationService) {
        this.eventRepository = eventRepository;
        this.validator = validator;
        this.notificationService = notificationService;
    }

    public Event createEvent(Event event) {
        Set<ConstraintViolation<Event>> violations = validator.validate(event);

        if (!violations.isEmpty()) {
            throw new ConstraintViolationException(violations);
        }

        if (!event.getDateTime().isAfter(LocalDateTime.now())) {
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

    public Optional<Event> getEventById(Long eventId) {
        return eventRepository.findByIdWithHostIds(eventId);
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
                .upcoming(LocalDateTime.now())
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
}
