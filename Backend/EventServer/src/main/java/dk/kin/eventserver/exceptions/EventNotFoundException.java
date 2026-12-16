package dk.kin.eventserver.exceptions;

public class EventNotFoundException extends RuntimeException {
    public EventNotFoundException(Long eventId) {
        super("Event not found: " + eventId);
    }
}