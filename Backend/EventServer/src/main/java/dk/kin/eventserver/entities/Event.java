package dk.kin.eventserver.entities;

import jakarta.persistence.*;
import jakarta.validation.constraints.*;
import lombok.AccessLevel;
import lombok.Getter;
import lombok.Setter;
import org.hibernate.Hibernate;
import org.hibernate.annotations.BatchSize;
import org.hibernate.annotations.ColumnDefault;

import java.time.LocalDateTime;
import java.util.Collections;
import java.util.HashSet;
import java.util.Objects;
import java.util.Set;

@Getter
@Setter
@Entity
@Table(name = "events")
public class Event {

    @Setter(AccessLevel.NONE)
    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @NotBlank
    @Column(nullable = false)
    private String title;

    @NotBlank
    @Column(nullable = false)
    private String shortDescription;

    @Column(columnDefinition = "TEXT")
    private String longDescription;

    @NotBlank
    @Column(nullable = false)
    private String location;

    @Positive
    private int maxParticipants;

    @Setter(AccessLevel.NONE)
    @NotNull
    @Enumerated(EnumType.STRING)
    @ColumnDefault("'ACTIVE'")
    @Column(nullable = false)
    private EventStatus status = EventStatus.ACTIVE;

    @NotNull
    @Column(nullable = false)
    private LocalDateTime dateTime;

    @Getter(AccessLevel.NONE)
    @Setter(AccessLevel.NONE)
    @BatchSize(size = 32)
    @ElementCollection
    @NotNull
    @Size(min = 1)
    @CollectionTable(
            name = "event_hosts",
            joinColumns = @JoinColumn(name = "event_id", nullable = false))
    @Column(name = "user_id", nullable = false)
    private Set<@NotNull Long> hostIds = new HashSet<>();

    public Set<Long> getHostIds() {
        return Collections.unmodifiableSet(hostIds);
    }

    public void setHostIds(Set<Long> hostIds) {
        if (hostIds == null || hostIds.isEmpty()) {
            throw new IllegalArgumentException("An event must have at least one host");
        }

        if (hostIds.stream().anyMatch(Objects::isNull)) {
            throw new IllegalArgumentException("Host ID cannot be null");
        }

        this.hostIds = new HashSet<>(hostIds);
    }

    public void addHost(Long userId) {
        if (userId == null) {
            throw new IllegalArgumentException("Host ID cannot be null");
        }

        hostIds.add(userId);
    }

    public void removeHost(Long userId) {
        if (userId == null) {
            throw new IllegalArgumentException("Host ID cannot be null");
        }

        if (!hostIds.contains(userId)) {
            throw new IllegalArgumentException("Host is not associated with this event");
        }

        if (hostIds.size() <= 1) {
            throw new IllegalStateException("An event must have at least one host");
        }

        hostIds.remove(userId);
    }

    public void cancel() {
        if (status == EventStatus.CANCELLED) {
            throw new IllegalStateException("Event is already cancelled");
        }

        if (!dateTime.isAfter(LocalDateTime.now())) {
            throw new IllegalStateException("Event has already started");
        }

        status = EventStatus.CANCELLED;
    }

    public void initializeHostIds() {
        Hibernate.initialize(hostIds);
    }
}