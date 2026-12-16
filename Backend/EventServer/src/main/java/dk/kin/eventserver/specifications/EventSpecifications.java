package dk.kin.eventserver.specifications;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventStatus;
import org.springframework.data.jpa.domain.Specification;

import java.time.LocalDateTime;

public class EventSpecifications
{
    private EventSpecifications() {}

    public static Specification<Event> upcoming(LocalDateTime now) {
        return ((root, query, cb) ->
                cb.greaterThan(root.get("dateTime"), now));
    }

    public static Specification<Event> startsAfter(LocalDateTime dateTime) {
        return (((root, query, cb) ->
                cb.greaterThanOrEqualTo(root.get("dateTime"), dateTime)));
    }

    public static Specification<Event> startsBefore(LocalDateTime dateTime) {
        return (((root, query, cb) ->
                cb.lessThan(root.get("dateTime"), dateTime)));
    }

    public static Specification<Event> maxParticipants(int maxParticipants) {
        return (((root, query, cb) ->
                cb.lessThanOrEqualTo(root.get("maxParticipants"), maxParticipants)));
    }

    public static Specification<Event> active() {
        return ((root, query, cb) ->
                cb.equal(root.get("status"), EventStatus.ACTIVE));
    }
}
