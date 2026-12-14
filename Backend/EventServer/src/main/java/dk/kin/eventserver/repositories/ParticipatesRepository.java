package dk.kin.eventserver.repositories;

import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.stereotype.Repository;

import java.util.Collection;
import java.util.List;
import java.util.Optional;

@Repository
public interface ParticipatesRepository extends JpaRepository<Participates, Long> {

    Optional<Participates> findByEvent_IdAndUserId(
            Long eventId,
            Long userId
    );

    boolean existsByEvent_IdAndUserIdAndStatusIn(
            Long eventId,
            Long userId,
            Collection<ParticipationStatus> statuses
    );

    long countByEvent_IdAndStatus(Long eventId, ParticipationStatus status);

    List<Participates> findByEvent_IdAndStatusOrderBySignupTimeAsc(
            Long eventId,
            ParticipationStatus status
    );

    List<Participates> findByEvent_IdAndStatusIn(
            Long eventId,
            Collection<ParticipationStatus> statuses
    );
}