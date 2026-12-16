package dk.kin.eventserver.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Notification;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.repositories.NotificationRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

import java.util.List;
import java.util.Objects;

@Slf4j
@Service
public class NotificationService {

    private static final List<ParticipationStatus> ACTIVE_PARTICIPATION =
            List.of(ParticipationStatus.SIGNED_UP, ParticipationStatus.WAITING_LIST);

    private final NotificationRepository notificationRepository;
    private final ParticipatesRepository participatesRepository;

    public NotificationService(
            NotificationRepository notificationRepository,
            ParticipatesRepository participatesRepository) {
        this.notificationRepository = notificationRepository;
        this.participatesRepository = participatesRepository;
    }

    @Transactional
    public List<Notification> notifyParticipants(Event event, NotificationType type, Long actingUserId) {
        List<Long> userIds = participatesRepository
                .findByEvent_IdAndStatusIn(event.getId(), ACTIVE_PARTICIPATION)
                .stream()
                .map(Participates::getUserId)
                .filter(userId -> !Objects.equals(userId, actingUserId))
                .distinct()
                .toList();

        if (userIds.isEmpty()) {
            return List.of();
        }

        List<Notification> notifications = userIds.stream()
                .map(userId -> new Notification(userId, event, type))
                .toList();

        List<Notification> saved = notificationRepository.saveAll(notifications);

        log.info("Created {} {} notifications for event {}", saved.size(), type, event.getId());

        return saved;
    }

    @Transactional
    public Notification notifyUser(Event event, Long userId, NotificationType type) {
        Notification saved = notificationRepository.save(new Notification(userId, event, type));

        log.info("Created {} notification for user {} on event {}", type, userId, event.getId());

        return saved;
    }

    @Transactional(readOnly = true)
    public List<Notification> getNotifications(Long userId) {
        return notificationRepository.findByUserIdNewestFirst(userId);
    }

    @Transactional(readOnly = true)
    public long countUnread(Long userId) {
        return notificationRepository.countByUserIdAndReadFalse(userId);
    }

    @Transactional
    public Notification markAsRead(Long notificationId, Long userId) {
        Notification notification = notificationRepository
                .findByIdAndUserId(notificationId, userId)
                .orElseThrow(() -> new ResourceNotFoundException("Notification not found"));

        notification.markAsRead();

        return notification;
    }
}
