package dk.kin.eventserver.unit.grpc;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Notification;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.grpc.EventStatus;
import dk.kin.eventserver.grpc.GetNotificationsRequest;
import dk.kin.eventserver.grpc.GetUnreadCountRequest;
import dk.kin.eventserver.grpc.MarkNotificationAsReadRequest;
import dk.kin.eventserver.grpc.NotificationGrpcService;
import dk.kin.eventserver.grpc.NotificationItem;
import dk.kin.eventserver.grpc.NotificationListResponse;
import dk.kin.eventserver.grpc.NotificationType;
import dk.kin.eventserver.grpc.UnreadCountResponse;
import dk.kin.eventserver.services.NotificationService;
import io.grpc.Status;
import io.grpc.StatusRuntimeException;
import io.grpc.stub.StreamObserver;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.test.util.ReflectionTestUtils;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Set;

import static org.assertj.core.api.Assertions.*;
import static org.mockito.ArgumentMatchers.*;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
@DisplayName("Notification gRPC service")
class NotificationGrpcServiceTest {

    private static final long USER_ID = 10L;
    private static final LocalDateTime CREATED_AT = LocalDateTime.of(2026, 12, 12, 14, 30);

    @Mock
    private NotificationService notificationService;

    @Mock
    private StreamObserver<NotificationListResponse> listObserver;

    @Mock
    private StreamObserver<UnreadCountResponse> countObserver;

    @Mock
    private StreamObserver<NotificationItem> itemObserver;

    @InjectMocks
    private NotificationGrpcService grpcService;

    private Event event;

    @BeforeEach
    void setUp() {
        event = new Event();
        ReflectionTestUtils.setField(event, "id", 7L);
        event.setTitle("Brætspilsaften");
        event.setShortDescription("Spil");
        event.setLocation("Horsens");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(3));
        event.setHostIds(Set.of(99L));
    }

    @Test
    @DisplayName("Maps notifications and counts the unread ones")
    void getNotificationsMapsResponse() {
        Notification unread = notification(1L, dk.kin.eventserver.entities.NotificationType.EVENT_CANCELLED, false);
        Notification read = notification(2L,
                dk.kin.eventserver.entities.NotificationType.PROMOTED_FROM_WAITING_LIST, true);
        event.cancel();
        when(notificationService.getNotifications(USER_ID)).thenReturn(List.of(unread, read));

        grpcService.getNotifications(
                GetNotificationsRequest.newBuilder().setUserId(USER_ID).build(), listObserver);

        ArgumentCaptor<NotificationListResponse> captor =
                ArgumentCaptor.forClass(NotificationListResponse.class);
        verify(listObserver).onNext(captor.capture());
        verify(listObserver).onCompleted();

        NotificationListResponse response = captor.getValue();
        NotificationItem first = response.getNotifications(0);

        assertThat(response.getUnreadCount()).isEqualTo(1);
        assertThat(response.getNotificationsList()).hasSize(2);
        assertThat(first.getId()).isEqualTo(1L);
        assertThat(first.getEventId()).isEqualTo(7L);
        assertThat(first.getEventTitle()).isEqualTo("Brætspilsaften");
        assertThat(first.getEventStatus()).isEqualTo(EventStatus.EVENT_STATUS_CANCELLED);
        assertThat(first.getType()).isEqualTo(NotificationType.NOTIFICATION_TYPE_EVENT_CANCELLED);
        assertThat(first.getCreatedAt()).isEqualTo(CREATED_AT.toString());
        assertThat(first.getRead()).isFalse();
        assertThat(response.getNotifications(1).getType())
                .isEqualTo(NotificationType.NOTIFICATION_TYPE_PROMOTED_FROM_WAITING_LIST);
        assertThat(response.getNotifications(1).getRead()).isTrue();
    }

    @Test
    @DisplayName("Returns an empty list when the user has no notifications")
    void getNotificationsReturnsEmptyList() {
        when(notificationService.getNotifications(USER_ID)).thenReturn(List.of());

        grpcService.getNotifications(
                GetNotificationsRequest.newBuilder().setUserId(USER_ID).build(), listObserver);

        ArgumentCaptor<NotificationListResponse> captor =
                ArgumentCaptor.forClass(NotificationListResponse.class);
        verify(listObserver).onNext(captor.capture());

        assertThat(captor.getValue().getNotificationsList()).isEmpty();
        assertThat(captor.getValue().getUnreadCount()).isZero();
    }

    @Test
    @DisplayName("Rejects a non-positive user ID")
    void getNotificationsRejectsInvalidUserId() {
        grpcService.getNotifications(
                GetNotificationsRequest.newBuilder().setUserId(0).build(), listObserver);

        assertThat(captureError(listObserver).getCode()).isEqualTo(Status.Code.INVALID_ARGUMENT);
        verifyNoInteractions(notificationService);
    }

    @Test
    @DisplayName("Returns the unread count")
    void getUnreadCountReturnsCount() {
        when(notificationService.countUnread(USER_ID)).thenReturn(4L);

        grpcService.getUnreadCount(
                GetUnreadCountRequest.newBuilder().setUserId(USER_ID).build(), countObserver);

        ArgumentCaptor<UnreadCountResponse> captor = ArgumentCaptor.forClass(UnreadCountResponse.class);
        verify(countObserver).onNext(captor.capture());
        verify(countObserver).onCompleted();

        assertThat(captor.getValue().getUnreadCount()).isEqualTo(4);
    }

    @Test
    @DisplayName("Marks a notification as read and returns it")
    void markAsReadReturnsNotification() {
        Notification notification =
                notification(3L, dk.kin.eventserver.entities.NotificationType.EVENT_CANCELLED, true);
        when(notificationService.markAsRead(3L, USER_ID)).thenReturn(notification);

        grpcService.markNotificationAsRead(
                MarkNotificationAsReadRequest.newBuilder()
                        .setNotificationId(3L)
                        .setUserId(USER_ID)
                        .build(),
                itemObserver);

        ArgumentCaptor<NotificationItem> captor = ArgumentCaptor.forClass(NotificationItem.class);
        verify(itemObserver).onNext(captor.capture());
        verify(itemObserver).onCompleted();

        assertThat(captor.getValue().getId()).isEqualTo(3L);
        assertThat(captor.getValue().getRead()).isTrue();
    }

    @Test
    @DisplayName("Returns NOT_FOUND for a missing notification or one owned by another user")
    void markAsReadReturnsNotFound() {
        when(notificationService.markAsRead(3L, USER_ID))
                .thenThrow(new ResourceNotFoundException("Notification not found"));

        grpcService.markNotificationAsRead(
                MarkNotificationAsReadRequest.newBuilder()
                        .setNotificationId(3L)
                        .setUserId(USER_ID)
                        .build(),
                itemObserver);

        Status status = captureError(itemObserver);
        assertThat(status.getCode()).isEqualTo(Status.Code.NOT_FOUND);
        assertThat(status.getDescription()).isEqualTo("Notification not found");
    }

    @Test
    @DisplayName("Returns INTERNAL without leaking details on unexpected errors")
    void unexpectedErrorReturnsInternal() {
        when(notificationService.countUnread(USER_ID)).thenThrow(new RuntimeException("database down"));

        grpcService.getUnreadCount(
                GetUnreadCountRequest.newBuilder().setUserId(USER_ID).build(), countObserver);

        Status status = captureError(countObserver);
        assertThat(status.getCode()).isEqualTo(Status.Code.INTERNAL);
        assertThat(status.getDescription()).isEqualTo("An unexpected error occurred");
    }

    private Notification notification(
            long id,
            dk.kin.eventserver.entities.NotificationType type,
            boolean read) {
        Notification notification = new Notification(USER_ID, event, type);
        ReflectionTestUtils.setField(notification, "id", id);
        ReflectionTestUtils.setField(notification, "createdAt", CREATED_AT);
        if (read) {
            notification.markAsRead();
        }
        return notification;
    }

    private Status captureError(StreamObserver<?> observer) {
        ArgumentCaptor<Throwable> captor = ArgumentCaptor.forClass(Throwable.class);
        verify(observer).onError(captor.capture());
        verify(observer, never()).onCompleted();
        assertThat(captor.getValue()).isInstanceOf(StatusRuntimeException.class);
        return ((StatusRuntimeException) captor.getValue()).getStatus();
    }
}
