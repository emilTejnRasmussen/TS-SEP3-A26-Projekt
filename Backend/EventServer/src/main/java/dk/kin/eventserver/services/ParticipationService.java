package dk.kin.eventserver.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventStatus;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import dk.kin.eventserver.entities.ParticipationStatus;
import lombok.extern.slf4j.Slf4j;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.transaction.support.TransactionSynchronization;
import org.springframework.transaction.support.TransactionSynchronizationManager;

import java.time.LocalDateTime;
import java.time.ZoneId;
import java.util.List;
import java.util.stream.IntStream;

@Slf4j
@Service
public class ParticipationService {

    private final ParticipatesRepository participatesRepository;
    private final EventRepository eventRepository;
    private final NotificationService notificationService;

    public ParticipationService(
            ParticipatesRepository participatesRepository,
            EventRepository eventRepository,
            NotificationService notificationService) {
        this.participatesRepository = participatesRepository;
        this.eventRepository = eventRepository;
        this.notificationService = notificationService;
    }

    @Transactional(propagation = Propagation.MANDATORY)
    public void promoteWaitingList(Event event, long availableSpots) {
        if (availableSpots <= 0) {
            return;
        }

        List<Participates> waitingList = participatesRepository
                        .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                                event.getId(),
                                ParticipationStatus.WAITING_LIST);

        waitingList.stream()
                .limit(availableSpots)
                .forEach(participant -> {
                    participant.setStatus(ParticipationStatus.SIGNED_UP);

                    participatesRepository.save(participant);

                    notificationService.notifyUser(
                            event,
                            participant.getUserId(),
                            NotificationType.PROMOTED_FROM_WAITING_LIST
                    );
                });
    }

    // PARTICIPATION CRUD

    // Signing up for an event
    @Transactional
    public ParticipationStatus joinEvent(Long eventId, Long userId) {
        Event event = eventRepository.findByIdForUpdate(eventId)
                .orElseThrow(() -> new ResourceNotFoundException("Event not found"));

        validateEventIsActive(event);
        validateUserIsNotHost(event, userId);
        validateEventHasNotStarted(event);
        validateUserIsNotAlreadyParticipating(eventId, userId);

        ParticipationStatus status;
        Participates participation = participatesRepository
                .findByEvent_IdAndUserId(eventId, userId)
                .orElseGet(Participates::new);

        if (validateEventHasAvailableSpots(event)) {
            status = ParticipationStatus.SIGNED_UP;
        } else {
            status = ParticipationStatus.WAITING_LIST;
        }

        participation.setEvent(event);
        participation.setUserId(userId);

        if (participation.getStatus() == ParticipationStatus.CANCELLED) {
            participation.renewSignup();
        }

        participation.setStatus(status);

        participatesRepository.save(participation);

        logAfterCommit(() -> log.info(
                "User {} joined event {} with status {}",
                userId,
                eventId,
                status
        ));

        return status;
    }

    @Transactional
    public void cancelParticipation(Long eventId, Long userId) {
        Event event = eventRepository.findByIdForUpdate(eventId)
                .orElseThrow(() -> new ResourceNotFoundException("Event not found"));

        validateEventIsActive(event);

        Participates participation = participatesRepository
                .findByEvent_IdAndUserId(eventId, userId)
                .orElseThrow(() -> new ResourceNotFoundException("Participation not found"));

        validateUserIsParticipating(eventId, userId);
        validateEventHasNotStarted(event);

        ParticipationStatus previousStatus = participation.getStatus();

        participation.setStatus(ParticipationStatus.CANCELLED);

        if (previousStatus == ParticipationStatus.SIGNED_UP) {
            promoteWaitingList(event, 1L);
        }

        participatesRepository.save(participation);

        logAfterCommit(() -> log.info(
                "User {} cancelled participation in event {}",
                userId,
                eventId
        ));
    }


    // VALIDATIONS

    // A user cannot participate in their own event if they are the host
    public void validateUserIsNotHost(Event event, Long userId) {
        if (event.getHostIds().contains(userId)) {
            throw new IllegalArgumentException(
                    "Hosts cannot participate in their own events"
            );
        }
    }

    // A user can only have one participation in an event
    public void validateUserIsNotAlreadyParticipating(Long eventId, Long userId) {
        if (participatesRepository.existsByEvent_IdAndUserIdAndStatusIn(
                eventId,
                userId,
                List.of(ParticipationStatus.SIGNED_UP, ParticipationStatus.WAITING_LIST)
        )) {
            throw new IllegalArgumentException(
                    "User is already participating in this event."
            );
        }
    }

    public void validateUserIsParticipating(Long eventId, Long userId) {
        if (!participatesRepository.existsByEvent_IdAndUserIdAndStatusIn(
                eventId,
                userId,
                List.of(ParticipationStatus.SIGNED_UP, ParticipationStatus.WAITING_LIST)
        )) {
            throw new IllegalArgumentException(
                    "User is not participating in this event."
            );
        }
    }

    // A user cannot sign up to an already started event
    public void validateEventHasNotStarted(Event event) {
        if (event.getDateTime().isBefore(LocalDateTime.now(ZoneId.of("Europe/Copenhagen")))) {
            throw new IllegalArgumentException(
                    "Event has already started."
            );
        }
    }

    // Event must have free spots
    public boolean validateEventHasAvailableSpots(Event event) {
        return event.getMaxParticipants() > participatesRepository.countByEvent_IdAndStatus(event.getId(), ParticipationStatus.SIGNED_UP);
    }

    private void validateEventIsActive(Event event) {
        if (event.getStatus() != EventStatus.ACTIVE) {
            throw new IllegalStateException("Event is cancelled.");
        }
    }

    // GETTERS

    public long getParticipantCount(Long eventId) {
        return participatesRepository.countByEvent_IdAndStatus(
                eventId, ParticipationStatus.SIGNED_UP
        );
    }

    public List<Long> getParticipationIds(Long eventId, ParticipationStatus status) {
        return participatesRepository.findByEvent_IdAndStatusOrderBySignupTimeAsc(
                        eventId, status
                ).stream()
                .map(Participates::getUserId)
                .toList();
    }

    public List<Participates> getParticipationsByStatus(Long eventId, ParticipationStatus status) {
        return participatesRepository.findByEvent_IdAndStatusOrderBySignupTimeAsc(eventId, status);
    }

    public int getPlaceOnWaitingList(Long eventId, Long userId) {
        List<Participates> waitingList =
                participatesRepository.findByEvent_IdAndStatusOrderBySignupTimeAsc(
                        eventId, ParticipationStatus.WAITING_LIST
                );

        return IntStream.range(0, waitingList.size())
                .filter(i -> waitingList.get(i).getUserId().equals(userId))
                .map(i -> i + 1)
                .findFirst()
                .orElseThrow(() -> new IllegalStateException(
                        "User was not found on waiting list"
                ));
    }

    // LOGGING AFTER TRANSACTION COMMITTED
    private void logAfterCommit(Runnable logAction) {
        TransactionSynchronizationManager.registerSynchronization(
                new TransactionSynchronization() {
                    @Override
                    public void afterCommit() {
                        logAction.run();
                    }
                }
        );
    }

}
