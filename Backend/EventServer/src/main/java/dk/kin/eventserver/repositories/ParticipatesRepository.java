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

    Optional<Participates> findByEventIdAndUserId(
            Long eventId,
            Long userId
    );

    boolean existsByEventIdAndUserIdAndStatusIn(
            Long eventId,
            Long userId,
            Collection<ParticipationStatus> statuses
    );

    long countByEventIdAndStatus(Long eventId, ParticipationStatus status);

    List<Participates> findByEventIdAndStatusOrderBySignupTimeAsc(
            Long eventId,
            ParticipationStatus status
    );
}