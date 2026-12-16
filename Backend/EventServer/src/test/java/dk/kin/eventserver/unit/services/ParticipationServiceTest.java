package dk.kin.eventserver.unit.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import dk.kin.eventserver.services.NotificationService;
import dk.kin.eventserver.services.ParticipationService;
import dk.kin.eventserver.entities.NotificationType;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.InOrder;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.test.util.ReflectionTestUtils;
import org.springframework.transaction.support.TransactionSynchronizationManager;

import java.time.LocalDateTime;
import java.util.Collection;
import java.util.HashSet;
import java.util.List;
import java.util.Optional;
import java.util.Set;

import static org.assertj.core.api.Assertions.*;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
@DisplayName("Participation service")
class ParticipationServiceTest {

    private static final Long EVENT_ID = 1L;
    private static final Long USER_ID = 10L;
    private static final Long HOST_ID = 99L;

    @Mock
    private ParticipatesRepository participatesRepository;

    @Mock
    private EventRepository eventRepository;

    @Mock
    private NotificationService notificationService;

    @InjectMocks
    private ParticipationService participationService;

    private Event event;

    @BeforeEach
    void setUp() {
        event = createEvent();
        TransactionSynchronizationManager.initSynchronization();
    }

    @AfterEach
    void tearDown() {
        if (TransactionSynchronizationManager.isSynchronizationActive()) {
            TransactionSynchronizationManager.clearSynchronization();
        }
    }

    // ==================================================
    // JOIN EVENT
    // ==================================================

    @Nested
    @DisplayName("Join event")
    class JoinEventTests {

        @Nested
        @DisplayName("Successful participation")
        class SuccessfulParticipation {

            @BeforeEach
            void setUp() {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(false);
            }

            @Test
            @DisplayName("Creates signed-up participation when spots are available")
            void createsSignedUpParticipationWhenSpotsAreAvailable() {
                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(9L);

                ParticipationStatus result =
                        participationService.joinEvent(EVENT_ID, USER_ID);

                ArgumentCaptor<Participates> captor =
                        ArgumentCaptor.forClass(Participates.class);

                verify(participatesRepository).save(captor.capture());

                Participates saved = captor.getValue();

                assertThat(result)
                        .isEqualTo(ParticipationStatus.SIGNED_UP);

                assertThat(saved.getEvent().getId()).isEqualTo(EVENT_ID);
                assertThat(saved.getUserId()).isEqualTo(USER_ID);
                assertThat(saved.getStatus())
                        .isEqualTo(ParticipationStatus.SIGNED_UP);
            }

            @Test
            @DisplayName("Creates waiting-list participation when event is full")
            void createsWaitingListParticipationWhenEventIsFull() {
                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(10L);

                ParticipationStatus result =
                        participationService.joinEvent(EVENT_ID, USER_ID);

                ArgumentCaptor<Participates> captor =
                        ArgumentCaptor.forClass(Participates.class);

                verify(participatesRepository).save(captor.capture());

                assertThat(result)
                        .isEqualTo(ParticipationStatus.WAITING_LIST);

                assertThat(captor.getValue().getStatus())
                        .isEqualTo(ParticipationStatus.WAITING_LIST);
            }

            @Test
            @DisplayName("Creates waiting-list participation when event is over capacity")
            void createsWaitingListParticipationWhenEventIsOverCapacity() {
                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(11L);

                ParticipationStatus result =
                        participationService.joinEvent(EVENT_ID, USER_ID);

                assertThat(result)
                        .isEqualTo(ParticipationStatus.WAITING_LIST);
            }

            @Test
            @DisplayName("Reactivates cancelled participation with a new signup time")
            void reactivatesCancelledParticipationWithNewSignupTime() {
                LocalDateTime oldSignupTime =
                        LocalDateTime.now().minusDays(2);

                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.CANCELLED,
                        oldSignupTime
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(5L);

                participationService.joinEvent(EVENT_ID, USER_ID);

                verify(participatesRepository).save(participation);

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.SIGNED_UP);

                assertThat(participation.getSignupTime())
                        .isAfter(oldSignupTime);
            }

            @Test
            @DisplayName("Reactivates cancelled participation on waiting list when event is full")
            void reactivatesCancelledParticipationOnWaitingListWhenEventIsFull() {
                LocalDateTime oldSignupTime =
                        LocalDateTime.now().minusDays(2);

                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.CANCELLED,
                        oldSignupTime
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(10L);

                participationService.joinEvent(EVENT_ID, USER_ID);

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.WAITING_LIST);

                assertThat(participation.getSignupTime())
                        .isAfter(oldSignupTime);
            }

            @Test
            @DisplayName("Acquires event lock before checking existing participation")
            void acquiresEventLockBeforeCheckingExistingParticipation() {
                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(5L);

                participationService.joinEvent(EVENT_ID, USER_ID);

                InOrder inOrder = inOrder(
                        eventRepository,
                        participatesRepository
                );

                inOrder.verify(eventRepository)
                        .findByIdForUpdate(EVENT_ID);

                inOrder.verify(participatesRepository)
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()
                        );
            }
        }

        @Nested
        @DisplayName("Invalid participation")
        class InvalidParticipation {

            @Test
            @DisplayName("Rejects participation in a missing event")
            void rejectsMissingEvent() {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.empty());

                assertThatThrownBy(() ->
                        participationService.joinEvent(EVENT_ID, USER_ID))
                        .isInstanceOf(ResourceNotFoundException.class)
                        .hasMessage("Event not found");

                verifyNoInteractions(participatesRepository);
            }

            @Test
            @DisplayName("Rejects participation by an event host")
            void rejectsHostParticipation() {
                event.setHostIds(new HashSet<>(Set.of(USER_ID)));

                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                assertThatThrownBy(() ->
                        participationService.joinEvent(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalArgumentException.class)
                        .hasMessage("Hosts cannot participate in their own events");

                verifyNoInteractions(participatesRepository);
            }

            @Test
            @DisplayName("Rejects participation in cancelled event")
            void rejectsCancelledEvent() {
                event.cancel();

                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                assertThatThrownBy(() ->
                        participationService.joinEvent(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalStateException.class)
                        .hasMessage("Event is cancelled.");

                verifyNoInteractions(participatesRepository);
                verifyNoInteractions(notificationService);
            }

            @Test
            @DisplayName("Rejects participation when event has started")
            void rejectsStartedEvent() {
                event.setDateTime(LocalDateTime.now().minusMinutes(1));

                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                assertThatThrownBy(() ->
                        participationService.joinEvent(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalArgumentException.class)
                        .hasMessage("Event has already started.");

                verifyNoInteractions(participatesRepository);
            }

            @Test
            @DisplayName("Rejects user who already has an active participation")
            void rejectsExistingParticipation() {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                assertThatThrownBy(() ->
                        participationService.joinEvent(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalArgumentException.class)
                        .hasMessage("User is already participating in this event.");

                verify(participatesRepository, never())
                        .findByEvent_IdAndUserId(anyLong(), anyLong());

                verify(participatesRepository, never())
                        .save(any());
            }

            @Test
            @DisplayName("Checks all relevant participation statuses when preventing duplicate participation")
            void checksAllRelevantStatusesWhenPreventingDuplicateParticipation() {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(false);

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                when(participatesRepository.countByEvent_IdAndStatus(
                        EVENT_ID, ParticipationStatus.SIGNED_UP))
                        .thenReturn(5L);

                participationService.joinEvent(EVENT_ID, USER_ID);

                ArgumentCaptor<Collection<ParticipationStatus>> captor =
                        ArgumentCaptor.forClass(Collection.class);

                verify(participatesRepository)
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), captor.capture()
                        );

                assertThat(captor.getValue()).containsExactlyInAnyOrder(
                        ParticipationStatus.SIGNED_UP,
                        ParticipationStatus.WAITING_LIST
                );
            }
        }
    }

    // ==================================================
    // CANCEL PARTICIPATION
    // ==================================================

    @Nested
    @DisplayName("Cancel participation")
    class CancelParticipationTests {

        @BeforeEach
        void setUp() {
            when(eventRepository.findByIdForUpdate(EVENT_ID))
                    .thenReturn(Optional.of(event));
        }

        @Nested
        @DisplayName("Successful cancellation")
        class SuccessfulCancellation {

            @Test
            @DisplayName("Cancels signed-up participation and promotes first waiting-list participant")
            void cancelsAndPromotesFirstWaitingListParticipant() {
                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.SIGNED_UP,
                        LocalDateTime.now().minusHours(2)
                );

                Participates firstWaiting = createParticipation(
                        20L,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now().minusHours(1)
                );

                Participates secondWaiting = createParticipation(
                        21L,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                when(participatesRepository
                        .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                                EVENT_ID, ParticipationStatus.WAITING_LIST))
                        .thenReturn(List.of(firstWaiting, secondWaiting));

                participationService.cancelParticipation(EVENT_ID, USER_ID);

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.CANCELLED);

                assertThat(firstWaiting.getStatus())
                        .isEqualTo(ParticipationStatus.SIGNED_UP);

                assertThat(secondWaiting.getStatus())
                        .isEqualTo(ParticipationStatus.WAITING_LIST);

                ArgumentCaptor<Participates> captor =
                        ArgumentCaptor.forClass(Participates.class);

                verify(participatesRepository, times(2))
                        .save(captor.capture());

                assertThat(captor.getAllValues())
                        .containsExactly(firstWaiting, participation);

                verify(notificationService).notifyUser(
                        event, 20L, NotificationType.PROMOTED_FROM_WAITING_LIST);
                verifyNoMoreInteractions(notificationService);
            }

            @Test
            @DisplayName("Cancels signed-up participation when waiting list is empty")
            void cancelsWithoutPromotionWhenWaitingListIsEmpty() {
                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.SIGNED_UP,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                when(participatesRepository
                        .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                                EVENT_ID, ParticipationStatus.WAITING_LIST))
                        .thenReturn(List.of());

                participationService.cancelParticipation(EVENT_ID, USER_ID);

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.CANCELLED);

                verify(participatesRepository).save(participation);
                verifyNoInteractions(notificationService);
            }

            @Test
            @DisplayName("Cancels waiting-list participation without promoting another participant")
            void cancelsWaitingListParticipationWithoutPromotion() {
                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                participationService.cancelParticipation(EVENT_ID, USER_ID);

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.CANCELLED);

                verify(participatesRepository).save(participation);

                verify(participatesRepository, never())
                        .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                                anyLong(), any()
                        );
            }

            @Test
            @DisplayName("Acquires event lock before loading participation")
            void acquiresEventLockBeforeLoadingParticipation() {
                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                participationService.cancelParticipation(EVENT_ID, USER_ID);

                InOrder inOrder = inOrder(
                        eventRepository,
                        participatesRepository
                );

                inOrder.verify(eventRepository)
                        .findByIdForUpdate(EVENT_ID);

                inOrder.verify(participatesRepository)
                        .findByEvent_IdAndUserId(EVENT_ID, USER_ID);
            }
        }

        @Nested
        @DisplayName("Invalid cancellation")
        class InvalidCancellation {

            @Test
            @DisplayName("Rejects cancellation when event does not exist")
            void rejectsMissingEvent() {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.empty());

                assertThatThrownBy(() ->
                        participationService.cancelParticipation(EVENT_ID, USER_ID))
                        .isInstanceOf(ResourceNotFoundException.class)
                        .hasMessage("Event not found");

                verifyNoInteractions(participatesRepository);
            }

            @Test
            @DisplayName("Rejects cancellation when participation does not exist")
            void rejectsMissingParticipation() {
                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.empty());

                assertThatThrownBy(() ->
                        participationService.cancelParticipation(EVENT_ID, USER_ID))
                        .isInstanceOf(ResourceNotFoundException.class)
                        .hasMessage("Participation not found");

                verify(participatesRepository, never())
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                anyLong(), anyLong(), anyCollection()
                        );

                verify(participatesRepository, never()).save(any());
            }

            @Test
            @DisplayName("Rejects cancellation of participation in cancelled event")
            void rejectsCancelledEvent() {
                event.cancel();

                assertThatThrownBy(() ->
                        participationService.cancelParticipation(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalStateException.class)
                        .hasMessage("Event is cancelled.");

                verifyNoInteractions(participatesRepository);
                verifyNoInteractions(notificationService);
            }

            @Test
            @DisplayName("Rejects cancellation by a user who is not participating")
            void rejectsNonParticipatingUser() {
                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.CANCELLED,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(false);

                assertThatThrownBy(() ->
                        participationService.cancelParticipation(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalArgumentException.class)
                        .hasMessage("User is not participating in this event.");

                verify(participatesRepository, never()).save(any());
            }

            @Test
            @DisplayName("Rejects cancellation when event has started")
            void rejectsCancellationAfterEventHasStarted() {
                event.setDateTime(LocalDateTime.now().minusMinutes(1));

                Participates participation = createParticipation(
                        USER_ID,
                        ParticipationStatus.SIGNED_UP,
                        LocalDateTime.now()
                );

                when(participatesRepository.findByEvent_IdAndUserId(
                        EVENT_ID, USER_ID))
                        .thenReturn(Optional.of(participation));

                when(participatesRepository
                        .existsByEvent_IdAndUserIdAndStatusIn(
                                eq(EVENT_ID), eq(USER_ID), anyCollection()))
                        .thenReturn(true);

                assertThatThrownBy(() ->
                        participationService.cancelParticipation(EVENT_ID, USER_ID))
                        .isInstanceOf(IllegalArgumentException.class)
                        .hasMessage("Event has already started.");

                assertThat(participation.getStatus())
                        .isEqualTo(ParticipationStatus.SIGNED_UP);

                verify(participatesRepository, never()).save(any());

                verify(participatesRepository, never())
                        .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                                anyLong(), any()
                        );
            }

        }
    }

    // ==================================================
    // PROMOTE WAITING LIST
    // ==================================================

    @Nested
    @DisplayName("Promote waiting list")
    class PromoteWaitingListTests {

        @Test
        @DisplayName("Promotes participants in signup order")
        void promotesParticipantsInSignupOrder() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            participationService.promoteWaitingList(event, 2L);

            assertThat(waitingList)
                    .extracting(Participates::getStatus)
                    .containsExactly(
                            ParticipationStatus.SIGNED_UP,
                            ParticipationStatus.SIGNED_UP,
                            ParticipationStatus.WAITING_LIST
                    );

            InOrder inOrder = inOrder(
                    participatesRepository,
                    notificationService
            );

            inOrder.verify(participatesRepository)
                    .save(waitingList.get(0));

            inOrder.verify(notificationService)
                    .notifyUser(
                            event, 20L,
                            NotificationType.PROMOTED_FROM_WAITING_LIST
                    );

            inOrder.verify(participatesRepository)
                    .save(waitingList.get(1));

            inOrder.verify(notificationService)
                    .notifyUser(
                            event, 21L,
                            NotificationType.PROMOTED_FROM_WAITING_LIST
                    );

            verify(participatesRepository, never())
                    .save(waitingList.get(2));

            verifyNoMoreInteractions(notificationService);
        }

        @Test
        @DisplayName("Promotes everyone when enough spots are available")
        void promotesEveryoneWhenEnoughSpotsAreAvailable() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            participationService.promoteWaitingList(event, 5L);

            assertThat(waitingList)
                    .extracting(Participates::getStatus)
                    .containsOnly(ParticipationStatus.SIGNED_UP);

            verify(participatesRepository, times(3))
                    .save(any(Participates.class));

            verify(notificationService, times(3))
                    .notifyUser(
                            eq(event),
                            anyLong(),
                            eq(NotificationType.PROMOTED_FROM_WAITING_LIST)
                    );
        }

        @Test
        @DisplayName("Does nothing when no spots are available")
        void doesNothingWhenNoSpotsAreAvailable() {
            participationService.promoteWaitingList(event, 0L);

            verifyNoInteractions(
                    participatesRepository,
                    notificationService
            );
        }

        @Test
        @DisplayName("Does nothing when waiting list is empty")
        void doesNothingWhenWaitingListIsEmpty() {
            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(List.of());

            participationService.promoteWaitingList(event, 5L);

            verify(participatesRepository, never())
                    .save(any());

            verifyNoInteractions(notificationService);
        }
    }

    // ==================================================
    // GETTERS
    // ==================================================

    @Nested
    @DisplayName("Getters")
    class GetterTests {

        @Test
        @DisplayName("Returns number of signed-up participants")
        void returnsParticipantCount() {
            when(participatesRepository.countByEvent_IdAndStatus(
                    EVENT_ID, ParticipationStatus.SIGNED_UP))
                    .thenReturn(7L);

            long result = participationService.getParticipantCount(EVENT_ID);

            assertThat(result).isEqualTo(7L);
        }

        @Test
        @DisplayName("Returns user IDs in signup order")
        void returnsParticipationIdsInSignupOrder() {
            Participates first = createParticipation(
                    20L,
                    ParticipationStatus.SIGNED_UP,
                    LocalDateTime.now().minusHours(2)
            );

            Participates second = createParticipation(
                    21L,
                    ParticipationStatus.SIGNED_UP,
                    LocalDateTime.now().minusHours(1)
            );

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.SIGNED_UP))
                    .thenReturn(List.of(first, second));

            List<Long> result = participationService.getParticipationIds(
                    EVENT_ID, ParticipationStatus.SIGNED_UP
            );

            assertThat(result).containsExactly(20L, 21L);
        }

        @Test
        @DisplayName("Returns user IDs for the requested participation status")
        void returnsParticipationIdsForRequestedStatus() {
            Participates waiting = createParticipation(
                    20L,
                    ParticipationStatus.WAITING_LIST,
                    LocalDateTime.now()
            );

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(List.of(waiting));

            List<Long> result = participationService.getParticipationIds(
                    EVENT_ID, ParticipationStatus.WAITING_LIST
            );

            assertThat(result).containsExactly(20L);
        }

        @Test
        @DisplayName("Returns empty list when there are no participants")
        void returnsEmptyParticipationIds() {
            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.SIGNED_UP))
                    .thenReturn(List.of());

            List<Long> result = participationService.getParticipationIds(
                    EVENT_ID, ParticipationStatus.SIGNED_UP
            );

            assertThat(result).isEmpty();
        }

        @Test
        @DisplayName("Returns first position on waiting list")
        void returnsFirstWaitingListPosition() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            int result = participationService.getPlaceOnWaitingList(
                    EVENT_ID, 20L
            );

            assertThat(result).isEqualTo(1);
        }

        @Test
        @DisplayName("Returns middle position on waiting list")
        void returnsMiddleWaitingListPosition() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            int result = participationService.getPlaceOnWaitingList(
                    EVENT_ID, 21L
            );

            assertThat(result).isEqualTo(2);
        }

        @Test
        @DisplayName("Returns last position on waiting list")
        void returnsLastWaitingListPosition() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            int result = participationService.getPlaceOnWaitingList(
                    EVENT_ID, 22L
            );

            assertThat(result).isEqualTo(3);
        }

        @Test
        @DisplayName("Rejects user who is not on waiting list")
        void rejectsUserNotOnWaitingList() {
            List<Participates> waitingList = createWaitingList();

            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(waitingList);

            assertThatThrownBy(() ->
                    participationService.getPlaceOnWaitingList(
                            EVENT_ID, 999L
                    ))
                    .isInstanceOf(IllegalStateException.class)
                    .hasMessage("User was not found on waiting list");
        }

        @Test
        @DisplayName("Rejects user when waiting list is empty")
        void rejectsUserWhenWaitingListIsEmpty() {
            when(participatesRepository
                    .findByEvent_IdAndStatusOrderBySignupTimeAsc(
                            EVENT_ID, ParticipationStatus.WAITING_LIST))
                    .thenReturn(List.of());

            assertThatThrownBy(() ->
                    participationService.getPlaceOnWaitingList(
                            EVENT_ID, USER_ID
                    ))
                    .isInstanceOf(IllegalStateException.class)
                    .hasMessage("User was not found on waiting list");
        }
    }

    // ==================================================
    // HELPERS
    // ==================================================

    private Event createEvent() {
        Event event = new Event();

        event.setTitle("Test event");
        event.setShortDescription("Short description");
        event.setLongDescription("Long description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(1));

        // HashSet avoids the Set.of().contains(null) issue
        event.setHostIds(new HashSet<>(Set.of(HOST_ID)));

        ReflectionTestUtils.setField(event, "id", EVENT_ID);

        return event;
    }

    private Participates createParticipation(
            Long userId,
            ParticipationStatus status,
            LocalDateTime signupTime) {

        Participates participation = new Participates();

        participation.setEvent(event);
        participation.setUserId(userId);
        participation.setStatus(status);

        ReflectionTestUtils.setField(
                participation, "signupTime", signupTime
        );

        return participation;
    }

    private List<Participates> createWaitingList() {
        return List.of(
                createParticipation(
                        20L,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now().minusHours(3)
                ),
                createParticipation(
                        21L,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now().minusHours(2)
                ),
                createParticipation(
                        22L,
                        ParticipationStatus.WAITING_LIST,
                        LocalDateTime.now().minusHours(1)
                )
        );
    }
}