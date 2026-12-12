package dk.kin.eventserver.grpc;

import dk.kin.eventserver.entities.Notification;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.services.NotificationService;
import io.grpc.Status;
import io.grpc.stub.StreamObserver;
import lombok.extern.slf4j.Slf4j;
import org.springframework.grpc.server.service.GrpcService;

import java.util.List;

@Slf4j
@GrpcService
public class NotificationGrpcService extends NotificationServiceGrpc.NotificationServiceImplBase {

    private final NotificationService notificationService;

    public NotificationGrpcService(NotificationService notificationService) {
        this.notificationService = notificationService;
    }

    @Override
    public void getNotifications(
            GetNotificationsRequest request,
            StreamObserver<NotificationListResponse> responseObserver) {
        try {
            requirePositive(request.getUserId(), "User ID");

            List<Notification> notifications =
                    notificationService.getNotifications(request.getUserId());

            int unreadCount = (int) notifications.stream()
                    .filter(notification -> !notification.isRead())
                    .count();

            NotificationListResponse.Builder response = NotificationListResponse.newBuilder()
                    .setUnreadCount(unreadCount);

            for (Notification notification : notifications) {
                response.addNotifications(toNotificationItem(notification));
            }

            responseObserver.onNext(response.build());
            responseObserver.onCompleted();

        } catch (Exception e) {
            handleException(e, responseObserver, "retrieving notifications");
        }
    }

    @Override
    public void getUnreadCount(
            GetUnreadCountRequest request,
            StreamObserver<UnreadCountResponse> responseObserver) {
        try {
            requirePositive(request.getUserId(), "User ID");

            long unreadCount = notificationService.countUnread(request.getUserId());

            responseObserver.onNext(UnreadCountResponse.newBuilder()
                    .setUnreadCount((int) unreadCount)
                    .build());
            responseObserver.onCompleted();

        } catch (Exception e) {
            handleException(e, responseObserver, "counting unread notifications");
        }
    }

    @Override
    public void markNotificationAsRead(
            MarkNotificationAsReadRequest request,
            StreamObserver<NotificationItem> responseObserver) {
        try {
            requirePositive(request.getNotificationId(), "Notification ID");
            requirePositive(request.getUserId(), "User ID");

            Notification notification = notificationService.markAsRead(
                    request.getNotificationId(),
                    request.getUserId()
            );

            responseObserver.onNext(toNotificationItem(notification));
            responseObserver.onCompleted();

        } catch (Exception e) {
            handleException(e, responseObserver, "marking notification as read");
        }
    }

    private void requirePositive(long value, String name) {
        if (value <= 0) {
            throw new IllegalArgumentException(name + " must be positive");
        }
    }

    private void handleException(
            Exception e,
            StreamObserver<?> responseObserver,
            String operation) {

        Status status;

        if (e instanceof ResourceNotFoundException) {
            log.debug("Notification request rejected while {}: {}", operation, e.getMessage());
            status = Status.NOT_FOUND.withDescription(e.getMessage());

        } else if (e instanceof IllegalArgumentException) {
            log.debug("Notification request rejected while {}: {}", operation, e.getMessage());
            status = Status.INVALID_ARGUMENT.withDescription(e.getMessage());

        } else {
            log.error("Unexpected error while {}", operation, e);
            status = Status.INTERNAL.withDescription("An unexpected error occurred");
        }

        responseObserver.onError(status.asRuntimeException());
    }

    private NotificationItem toNotificationItem(Notification notification) {
        return NotificationItem.newBuilder()
                .setId(notification.getId())
                .setEventId(notification.getEvent().getId())
                .setEventTitle(notification.getEvent().getTitle())
                .setEventStatus(toGrpcEventStatus(notification.getEvent().getStatus()))
                .setType(toGrpcType(notification.getType()))
                .setCreatedAt(notification.getCreatedAt().toString())
                .setRead(notification.isRead())
                .build();
    }

    private EventStatus toGrpcEventStatus(dk.kin.eventserver.entities.EventStatus status) {
        return switch (status) {
            case ACTIVE -> EventStatus.EVENT_STATUS_ACTIVE;
            case CANCELLED -> EventStatus.EVENT_STATUS_CANCELLED;
        };
    }

    private NotificationType toGrpcType(dk.kin.eventserver.entities.NotificationType type) {
        return switch (type) {
            case EVENT_CANCELLED -> NotificationType.NOTIFICATION_TYPE_EVENT_CANCELLED;
            case EVENT_UPDATED -> NotificationType.NOTIFICATION_TYPE_EVENT_UPDATED;
            case PROMOTED_FROM_WAITING_LIST -> NotificationType.NOTIFICATION_TYPE_PROMOTED_FROM_WAITING_LIST;
        };
    }
}
