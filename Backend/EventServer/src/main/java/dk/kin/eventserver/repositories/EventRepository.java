package dk.kin.eventserver.repositories;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.ParticipationStatus;
import jakarta.persistence.LockModeType;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.JpaSpecificationExecutor;
import org.springframework.data.jpa.repository.Lock;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.data.jpa.repository.EntityGraph;
import org.springframework.stereotype.Repository;

import java.util.List;
import java.util.Optional;

@Repository
public interface EventRepository extends JpaRepository<Event, Long>, JpaSpecificationExecutor<Event>
{
    List<Event> findByHostIdsContaining(Long hostId);

    @Query("SELECT p.event FROM Participates p WHERE p.userId = :userId AND p.status = :status")
    List<Event> findByParticipant(
            @Param("userId") Long userId,
            @Param("status") ParticipationStatus status);

    @Lock(LockModeType.PESSIMISTIC_WRITE)
    @Query("SELECT e FROM Event e WHERE e.id = :id")
    Optional<Event> findByIdForUpdate(@Param("id") Long id);

    @EntityGraph(attributePaths = "hostIds")
    @Query("SELECT e FROM Event e WHERE e.id = :eventId")
    Optional<Event> findByIdWithHostIds(@Param("eventId") Long eventId);
}
