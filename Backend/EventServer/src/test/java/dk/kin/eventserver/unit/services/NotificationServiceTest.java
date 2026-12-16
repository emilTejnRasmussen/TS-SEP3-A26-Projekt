package dk.kin.eventserver.unit.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Notification;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.repositories.NotificationRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import dk.kin.eventserver.services.NotificationService;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.test.util.ReflectionTestUtils;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Optional;
import java.util.Set;

import static org.assertj.core.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
@DisplayName("Notification service")
class NotificationServiceTest {

    private static final Long EVENT_ID = 1L;
    private static final Long HOST_ID = 99L;
    private static final Long USER_ID = 10L;

    @Mock
    private NotificationRepository notificationRepository;

    @Mock
    private ParticipatesRepository participatesRepository;

    @InjectMocks
    private NotificationService notificationService;

    private Event event;

    @BeforeEach
    void setUp() {
        event = new Event();
        ReflectionTestUtils.setField(event, "id", EVENT_ID);
        event.setTitle("Brætspilsaften");
        event.setShortDescription("Spil");
        event.setLocation("Horsens");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(3));
        event.setHostIds(Set.of(HOST_ID));
    }

    @Nested
    @DisplayName("notifyParticipants")
    class NotifyParticipants {

        @Test
        @DisplayName("Creates one notification per signed-up and waiting-list participant")
        void createsNotificationForEachActiveParticipant() {
            when(participatesRepository.findByEvent_IdAndStatusIn(eq(EVENT_ID), anyCollection()))
                    .thenReturn(List.of(
                            participation(10L, ParticipationStatus.SIGNED_UP),
                            participation(11L, ParticipationStatus.WAITING_LIST)
                    ));
            when(notificationRepository.saveAll(anyList()))
                    .thenAnswer(invocation -> invocation.getArgument(0));

            List<Notification> result = notificationService.notifyParticipants(
                    event, NotificationType.EVENT_CANCELLED, HOST_ID);

            assertThat(result)
                    .extracting(Notification::getUserId)
                    .containsExactly(10L, 11L);
            assertThat(result)
                    .allSatisfy(notification -> {
                        assertThat(notification.getEvent()).isSameAs(event);
                        assertThat(notification.getType()).isEqualTo(NotificationType.EVENT_CANCELLED);
                        assertThat(notification.isRead()).isFalse();
                    });
        }

        @Test
        @DisplayName("Only looks up signed-up and waiting-list participations")
        void looksUpActiveStatusesOnly() {
            when(participatesRepository.findByEvent_IdAndStatusIn(eq(EVENT_ID), anyCollection()))
                    .thenReturn(List.of());

            notificationService.notifyParticipants(event, NotificationType.EVENT_CANCELLED, HOST_ID);

            @SuppressWarnings("unchecked")
            ArgumentCaptor<java.util.Collection<ParticipationStatus>> captor =
                    ArgumentCaptor.forClass(java.util.Collection.class);

            verify(participatesRepository).findByEvent_IdAndStatusIn(eq(EVENT_ID), captor.capture());

            assertThat(captor.getValue())
                    .containsExactlyInAnyOrder(
                            ParticipationStatus.SIGNED_UP,
                            ParticipationStatus.WAITING_LIST);
        }

        @Test
        @DisplayName("Does not notify the user who performed the change")
        void skipsActingUser() {
            when(participatesRepository.findByEvent_IdAndStatusIn(eq(EVENT_ID), anyCollection()))
                    .thenReturn(List.of(
                            participation(10L, ParticipationStatus.SIGNED_UP),
                            participation(11L, ParticipationStatus.SIGNED_UP)
                    ));
            when(notificationRepository.saveAll(anyList()))
                    .thenAnswer(invocation -> invocation.getArgument(0));

            List<Notification> result = notificationService.notifyParticipants(
                    event, NotificationType.EVENT_UPDATED, 10L);

            assertThat(result)
                    .extracting(Notification::getUserId)
                    .containsExactly(11L);
        }

        @Test
        @DisplayName("Saves nothing when the event has no participants")
        void savesNothingWithoutParticipants() {
            when(participatesRepository.findByEvent_IdAndStatusIn(eq(EVENT_ID), anyCollection()))
                    .thenReturn(List.of());

            List<Notification> result = notificationService.notifyParticipants(
                    event, NotificationType.EVENT_CANCELLED, HOST_ID);

            assertThat(result).isEmpty();
            verifyNoInteractions(notificationRepository);
        }
    }

    @Nested
    @DisplayName("notifyUser")
    class NotifyUser {

        @Test
        @DisplayName("Saves a notification for the given user")
        void savesNotification() {
            when(notificationRepository.save(any(Notification.class)))
                    .thenAnswer(invocation -> invocation.getArgument(0));

            Notification result = notificationService.notifyUser(
                    event, USER_ID, NotificationType.PROMOTED_FROM_WAITING_LIST);

            assertThat(result.getUserId()).isEqualTo(USER_ID);
            assertThat(result.getEvent()).isSameAs(event);
            assertThat(result.getType()).isEqualTo(NotificationType.PROMOTED_FROM_WAITING_LIST);
        }

        @Test
        @DisplayName("Rejects a missing user ID")
        void rejectsMissingUserId() {
            assertThatThrownBy(() -> notificationService.notifyUser(
                    event, null, NotificationType.EVENT_CANCELLED))
                    .isInstanceOf(IllegalArgumentException.class);

            verifyNoInteractions(notificationRepository);
        }
    }

    @Nested
    @DisplayName("reading notifications")
    class Reading {

        @Test
        @DisplayName("Returns the user's notifications from the repository")
        void returnsNotifications() {
            List<Notification> notifications = List.of(
                    new Notification(USER_ID, event, NotificationType.EVENT_CANCELLED));
            when(notificationRepository.findByUserIdNewestFirst(USER_ID))
                    .thenReturn(notifications);

            assertThat(notificationService.getNotifications(USER_ID))
                    .isSameAs(notifications);
        }

        @Test
        @DisplayName("Returns the unread count from the repository")
        void returnsUnreadCount() {
            when(notificationRepository.countByUserIdAndReadFalse(USER_ID)).thenReturn(3L);

            assertThat(notificationService.countUnread(USER_ID)).isEqualTo(3L);
        }
    }

    @Nested
    @DisplayName("markAsRead")
    class MarkAsRead {

        @Test
        @DisplayName("Marks the user's own notification as read")
        void marksOwnNotificationAsRead() {
            Notification notification =
                    new Notification(USER_ID, event, NotificationType.EVENT_CANCELLED);
            when(notificationRepository.findByIdAndUserId(5L, USER_ID))
                    .thenReturn(Optional.of(notification));

            Notification result = notificationService.markAsRead(5L, USER_ID);

            assertThat(result).isSameAs(notification);
            assertThat(result.isRead()).isTrue();
        }

        @Test
        @DisplayName("Rejects a notification that is missing or belongs to another user")
        void rejectsUnknownNotification() {
            when(notificationRepository.findByIdAndUserId(5L, USER_ID))
                    .thenReturn(Optional.empty());

            assertThatThrownBy(() -> notificationService.markAsRead(5L, USER_ID))
                    .isInstanceOf(ResourceNotFoundException.class)
                    .hasMessage("Notification not found");
        }
    }

    private Participates participation(Long userId, ParticipationStatus status) {
        Participates participation = new Participates();
        participation.setEvent(event);
        participation.setUserId(userId);
        participation.setStatus(status);
        return participation;
    }
}
