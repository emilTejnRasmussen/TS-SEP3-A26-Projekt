package dk.kin.eventserver.entities;

import jakarta.persistence.*;
import java.time.LocalDateTime;
import dk.kin.eventserver.entities.Event;

@Entity
@Table(
        name = "participates",
        uniqueConstraints = @UniqueConstraint(
                columnNames = {"event_id", "user_id"}
        )
)
public class Participates {

    @Id
    @GeneratedValue(strategy = GenerationType.IDENTITY)
    private Long id;

    @ManyToOne(fetch = FetchType.LAZY, optional = false)
    @JoinColumn(name = "event_id", nullable = false)
    private Event event;

    @Column(name = "user_id", nullable = false)
    private Long userId;

    @Enumerated(EnumType.STRING)
    @Column(nullable = false)
    private ParticipationStatus status;

    @Column(nullable = false)
    private LocalDateTime signupTime;

    @PrePersist
    protected void onCreate() {
        signupTime = LocalDateTime.now();
    }

    public Long getId() {
        return id;
    }

    public Event getEvent() {
        return event;
    }

    public void setEvent(Event event) {
        this.event = event;
    }

    public Long getUserId() {
        return userId;
    }

    public void setUserId(Long userId) {
        this.userId = userId;
    }

    public ParticipationStatus getStatus() {
        return status;
    }

    public void setStatus(ParticipationStatus status) {
        this.status = status;
    }

    public LocalDateTime getSignupTime() {
        return signupTime;
    }

    public void renewSignup() {
        this.signupTime = LocalDateTime.now();
    }
}