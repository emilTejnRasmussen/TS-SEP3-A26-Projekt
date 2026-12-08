package dk.kin.eventserver.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.repositories.EventRepository;
import jakarta.validation.ConstraintViolation;
import jakarta.validation.ConstraintViolationException;
import jakarta.validation.Validator;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;
import java.util.Set;

@Slf4j
@Service
public class EventService {

    private final EventRepository eventRepository;
    private final Validator validator;

    public EventService(EventRepository eventRepository, Validator validator) {
        this.eventRepository = eventRepository;
        this.validator = validator;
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
            return eventRepository.findAll();
        }

        return eventRepository.findByHostIdsContaining(hostId);
    }

    public Optional<Event> getEventById(Long eventId) {
        return eventRepository.findByIdWithHostIds(eventId);
    }
}
