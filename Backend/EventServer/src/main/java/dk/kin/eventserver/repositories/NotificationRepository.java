package dk.kin.eventserver.repositories;

import dk.kin.eventserver.entities.Notification;
import org.springframework.data.jpa.repository.JpaRepository;
import org.springframework.data.jpa.repository.Query;
import org.springframework.data.repository.query.Param;
import org.springframework.stereotype.Repository;

import java.util.List;
import java.util.Optional;

@Repository
public interface NotificationRepository extends JpaRepository<Notification, Long> {

    @Query("""
            SELECT n FROM Notification n
            JOIN FETCH n.event
            WHERE n.userId = :userId
            ORDER BY n.createdAt DESC, n.id DESC
            """)
    List<Notification> findByUserIdNewestFirst(@Param("userId") Long userId);

    @Query("""
            SELECT n FROM Notification n
            JOIN FETCH n.event
            WHERE n.id = :id AND n.userId = :userId
            """)
    Optional<Notification> findByIdAndUserId(
            @Param("id") Long id,
            @Param("userId") Long userId
    );

    long countByUserIdAndReadFalse(Long userId);
}
