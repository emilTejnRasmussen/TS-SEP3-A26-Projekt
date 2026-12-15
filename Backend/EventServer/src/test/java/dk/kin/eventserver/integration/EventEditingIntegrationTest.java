package dk.kin.eventserver.integration;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.EventField;
import dk.kin.eventserver.entities.EventStatus;
import dk.kin.eventserver.entities.Notification;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.integration.config.TestDatabaseConfiguration;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.repositories.NotificationRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.ParticipationService;
import jakarta.validation.ConstraintViolationException;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.Timeout;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.EnumSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.context.annotation.Import;
import org.springframework.dao.DataIntegrityViolationException;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.test.context.bean.override.mockito.MockitoSpyBean;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Set;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;
import static org.mockito.ArgumentMatchers.any;
import static org.mockito.ArgumentMatchers.anyList;
import static org.mockito.Mockito.doThrow;
import static org.mockito.Mockito.verify;

@SpringBootTest(properties = {"spring.grpc.server.port=0"})
@Import(TestDatabaseConfiguration.class)
@Timeout(30)
class EventEditingIntegrationTest {

    private static final long HOST = 99L;
    private static final long CO_HOST = 98L;
    private static final LocalDateTime SIGNUP_START = LocalDateTime.of(2026, 1, 1, 12, 0);

    @Autowired private EventService eventService;
    @Autowired private ParticipationService participationService;
    @Autowired private EventRepository eventRepository;
    @Autowired private ParticipatesRepository participatesRepository;
    @MockitoSpyBean private NotificationRepository notificationRepository;
    @Autowired private JdbcTemplate jdbc;
    @Autowired private PlatformTransactionManager transactionManager;

    private TransactionTemplate transaction;
    private Event event;

    @BeforeEach
    void setUp() {
        transaction = new TransactionTemplate(transactionManager);
        transaction.setTimeout(15);
        notificationRepository.deleteAll();
        participatesRepository.deleteAll();
        eventRepository.deleteAll();

        event = new Event();
        event.setTitle("Original title");
        event.setShortDescription("Original summary");
        event.setLongDescription("Original description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(2);
        event.setDateTime(LocalDateTime.now().plusDays(2).withNano(0));
        event.setHostIds(Set.of(HOST, CO_HOST));
        event = eventRepository.saveAndFlush(event);
    }

    @Test
    void persistsAllEditableFieldsWithoutChangingIdentityHostsOrExistingParticipations() {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 1);
        addParticipation(20, ParticipationStatus.CANCELLED, 2);
        PersistedState before = readState();
        EventDetails requested = new EventDetails("Updated title", "Updated summary",
                "Updated description", "Copenhagen", 3, event.getDateTime().plusDays(1));

        eventService.updateEvent(event.getId(), CO_HOST, requested);

        // The service transaction has completed. Read through a fresh persistence context.
        PersistedState after = readState();
        assertThat(after.details()).isEqualTo(requested);
        assertThat(after.id()).isEqualTo(before.id());
        assertThat(after.hosts()).isEqualTo(before.hosts());
        assertThat(after.status()).isEqualTo(EventStatus.ACTIVE);
        assertThat(after.participations()).isEqualTo(before.participations());
        assertThat(after.notifications()).extracting(NotificationState::userId)
                .containsExactly(10L);
        assertThat(after.notifications()).extracting(NotificationState::type)
                .containsExactly(NotificationType.EVENT_UPDATED);
    }

    @Test
    void capacityIncreasePromotesOnlyTheEarliestWaitingUsersAndPreservesSignupIdentity() {
        addParticipation(11, ParticipationStatus.SIGNED_UP, 0);
        // Creation order and user IDs deliberately differ from signup order.
        addParticipation(30, ParticipationStatus.WAITING_LIST, 3);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        addParticipation(10, ParticipationStatus.WAITING_LIST, 2);
        addParticipation(40, ParticipationStatus.CANCELLED, -1);
        PersistedState before = readState();

        eventService.updateEvent(event.getId(), HOST, detailsWithCapacity(3));

        PersistedState after = readState();
        assertThat(after.details().maxParticipants()).isEqualTo(3);
        assertThat(after.participations()).filteredOn(p -> p.status() == ParticipationStatus.SIGNED_UP)
                .extracting(ParticipationState::userId).containsExactlyInAnyOrder(11L, 20L, 10L);
        assertThat(after.participations()).filteredOn(p -> p.status() == ParticipationStatus.WAITING_LIST)
                .extracting(ParticipationState::userId).containsExactly(30L);
        assertThat(after.participations()).filteredOn(p -> p.status() == ParticipationStatus.CANCELLED)
                .extracting(ParticipationState::userId).containsExactly(40L);
        assertThat(after.participations()).extracting(ParticipationState::id, ParticipationState::userId,
                        ParticipationState::signupTime)
                .containsExactlyElementsOf(before.participations().stream()
                        .map(p -> org.assertj.core.groups.Tuple.tuple(p.id(), p.userId(), p.signupTime())).toList());
        assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.PROMOTED_FROM_WAITING_LIST)
                .extracting(NotificationState::userId).containsExactly(20L, 10L);
        assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.EVENT_UPDATED)
                .extracting(NotificationState::userId).containsExactlyInAnyOrder(11L, 20L, 10L, 30L);
        assertThat(after.hosts()).containsExactlyInAnyOrder(HOST, CO_HOST);
        assertThat(after.id()).isEqualTo(before.id());
    }

    @ParameterizedTest
    @ValueSource(strings = {"blank-title", "blank-summary", "blank-location", "missing-date",
            "past-date", "zero-capacity", "below-signups"})
    void invalidUpdatesLeaveAllPersistedStateUnchanged(String invalidField) {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.SIGNED_UP, 1);
        addParticipation(30, ParticipationStatus.WAITING_LIST, 2);
        PersistedState before = readState();
        EventDetails valid = detailsWithCapacity(3);
        EventDetails invalid = switch (invalidField) {
            case "blank-title" -> new EventDetails(" ", valid.shortDescription(), valid.longDescription(),
                    valid.location(), 3, valid.dateTime());
            case "blank-summary" -> new EventDetails(valid.title(), " ", valid.longDescription(),
                    valid.location(), 3, valid.dateTime());
            case "blank-location" -> new EventDetails(valid.title(), valid.shortDescription(), valid.longDescription(),
                    " ", 3, valid.dateTime());
            case "missing-date" -> new EventDetails(valid.title(), valid.shortDescription(), valid.longDescription(),
                    valid.location(), 3, null);
            case "past-date" -> new EventDetails(valid.title(), valid.shortDescription(), valid.longDescription(),
                    valid.location(), 3, LocalDateTime.now().minusDays(1));
            case "zero-capacity" -> detailsWithCapacity(0);
            case "below-signups" -> detailsWithCapacity(1);
            default -> throw new AssertionError(invalidField);
        };
        Class<? extends RuntimeException> expected = switch (invalidField) {
            case "past-date" -> IllegalArgumentException.class;
            case "below-signups" -> IllegalStateException.class;
            default -> ConstraintViolationException.class;
        };

        assertThatThrownBy(() -> eventService.updateEvent(event.getId(), HOST, invalid)).isInstanceOf(expected);

        assertThat(readState()).isEqualTo(before);
    }

    @Test
    void capacityMayEqualTheRegisteredCountWithoutChangingWaitingUsers() {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        List<ParticipationState> before = readState().participations();

        eventService.updateEvent(event.getId(), HOST, detailsWithCapacity(1));

        PersistedState after = readState();
        assertThat(after.details().maxParticipants()).isEqualTo(1);
        assertThat(after.participations()).isEqualTo(before);
        assertThat(after.notifications()).allMatch(n -> n.type() == NotificationType.EVENT_UPDATED);
    }

    @ParameterizedTest
    @EnumSource(value = EventField.class, names = {"TITLE", "LOCATION", "DATE_TIME", "MAX_PARTICIPANTS"})
    void eachRelevantFieldCreatesPersistedNotificationsForActiveParticipants(EventField field) {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        addParticipation(30, ParticipationStatus.CANCELLED, 2);
        EventDetails requested = new EventDetails(field == EventField.TITLE ? "Changed" : event.getTitle(),
                event.getShortDescription(), event.getLongDescription(),
                field == EventField.LOCATION ? "Copenhagen" : event.getLocation(),
                field == EventField.MAX_PARTICIPANTS ? 3 : event.getMaxParticipants(),
                field == EventField.DATE_TIME ? event.getDateTime().plusDays(1) : event.getDateTime());

        eventService.updateEvent(event.getId(), HOST, requested);

        List<NotificationState> notifications = readState().notifications();
        assertThat(notifications).filteredOn(n -> n.type() == NotificationType.EVENT_UPDATED)
                .extracting(NotificationState::userId).containsExactlyInAnyOrder(10L, 20L);
        assertThat(notifications).allSatisfy(n -> {
            assertThat(n.eventId()).isEqualTo(event.getId());
            assertThat(n.createdAt()).isNotNull();
            assertThat(n.read()).isFalse();
        });
    }

    @ParameterizedTest
    @ValueSource(booleans = {false, true})
    void unchangedEventsAndDescriptionOnlyChangesDoNotCreateNotifications(boolean changeDescriptions) {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        List<ParticipationState> before = readState().participations();
        EventDetails requested = new EventDetails(event.getTitle(),
                changeDescriptions ? "Changed summary" : event.getShortDescription(),
                changeDescriptions ? "Changed description" : event.getLongDescription(),
                event.getLocation(), event.getMaxParticipants(), event.getDateTime());

        eventService.updateEvent(event.getId(), HOST, requested);

        PersistedState after = readState();
        assertThat(after.details()).isEqualTo(requested);
        assertThat(after.notifications()).isEmpty();
        assertThat(after.participations()).isEqualTo(before);
    }

    @Test
    void eventPromotionAndNotificationsBecomeVisibleTogetherOnlyAfterCommit() throws Exception {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        PersistedState before = readState();
        CountDownLatch staged = new CountDownLatch(1);
        CountDownLatch commit = new CountDownLatch(1);
        ExecutorService executor = Executors.newSingleThreadExecutor();
        try {
            Future<?> updating = executor.submit(() -> transaction.executeWithoutResult(status -> {
                eventService.updateEvent(event.getId(), HOST, detailsWithCapacity(3));
                eventRepository.flush();
                staged.countDown();
                await(commit);
            }));
            await(staged);

            // A separate transaction must see neither the update nor its side effects yet.
            assertThat(readState()).isEqualTo(before);
            commit.countDown();
            updating.get(10, TimeUnit.SECONDS);

            PersistedState after = readState();
            assertThat(after.details().maxParticipants()).isEqualTo(3);
            assertThat(after.participations()).allMatch(p -> p.status() == ParticipationStatus.SIGNED_UP);
            assertThat(after.notifications()).hasSize(3);
            assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.PROMOTED_FROM_WAITING_LIST)
                    .extracting(NotificationState::userId).containsExactly(20L);
            assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.EVENT_UPDATED)
                    .extracting(NotificationState::userId).containsExactlyInAnyOrder(10L, 20L);
        } finally {
            commit.countDown();
            executor.shutdownNow();
            assertThat(executor.awaitTermination(5, TimeUnit.SECONDS)).isTrue();
        }
    }

    @Test
    void failureCreatingUpdateNotificationsRollsBackEventPromotionAndAlreadyInsertedNotifications() {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        addParticipation(20, ParticipationStatus.WAITING_LIST, 1);
        PersistedState before = readState();
        doThrow(new DataIntegrityViolationException("Notification insert failed"))
                .when(notificationRepository).saveAll(anyList());

        assertThatThrownBy(() -> eventService.updateEvent(event.getId(), HOST, detailsWithCapacity(3)))
                .isInstanceOf(DataIntegrityViolationException.class).hasMessage("Notification insert failed");

        // The promotion notification was inserted before the later batch insert failed.
        verify(notificationRepository).save(any(Notification.class));
        verify(notificationRepository).saveAll(anyList());
        assertThat(readState()).isEqualTo(before);
    }

    @ParameterizedTest
    @ValueSource(booleans = {true, false})
    void concurrentEditAndJoinCannotOverbookInEitherLockOrder(boolean editFirst) throws Exception {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        Runnable edit = () -> eventService.updateEvent(event.getId(), HOST, detailsWithCapacity(1));
        Runnable join = () -> participationService.joinEvent(event.getId(), 20L);

        List<Outcome> outcomes = runContendingTransactions(editFirst ? edit : join, editFirst ? join : edit);

        assertThat(outcomes.getFirst().completed()).isTrue();
        PersistedState after = readState();
        long signedUp = after.participations().stream().filter(p -> p.status() == ParticipationStatus.SIGNED_UP).count();
        assertThat(signedUp).isLessThanOrEqualTo(after.details().maxParticipants());
        if (editFirst) {
            assertThat(outcomes.getLast().completed()).isTrue();
            assertThat(after.details().maxParticipants()).isEqualTo(1);
            assertThat(signedUp).isEqualTo(1);
            assertThat(after.participations()).filteredOn(p -> p.userId() == 20L)
                    .extracting(ParticipationState::status).containsExactly(ParticipationStatus.WAITING_LIST);
        } else {
            assertThat(outcomes.getLast().failure()).contains("Capacity cannot be lower");
            assertThat(after.details().maxParticipants()).isEqualTo(2);
            assertThat(signedUp).isEqualTo(2);
            assertThat(after.notifications()).isEmpty();
        }
    }

    @ParameterizedTest
    @ValueSource(booleans = {true, false})
    void concurrentCancellationAndEditPreserveStateInEitherLockOrder(boolean editFirst) throws Exception {
        addParticipation(10, ParticipationStatus.SIGNED_UP, 0);
        EventDetails changed = new EventDetails("Changed title", event.getShortDescription(), event.getLongDescription(),
                event.getLocation(), event.getMaxParticipants(), event.getDateTime());
        Runnable edit = () -> eventService.updateEvent(event.getId(), HOST, changed);
        Runnable cancel = () -> eventService.cancelEvent(event.getId(), HOST);

        List<Outcome> outcomes = runContendingTransactions(editFirst ? edit : cancel, editFirst ? cancel : edit);

        assertThat(outcomes.getFirst().completed()).isTrue();
        PersistedState after = readState();
        assertThat(after.status()).isEqualTo(EventStatus.CANCELLED);
        assertThat(after.participations()).extracting(ParticipationState::status)
                .containsExactly(ParticipationStatus.SIGNED_UP);
        assertThat(after.hosts()).containsExactlyInAnyOrder(HOST, CO_HOST);
        assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.EVENT_CANCELLED).hasSize(1);
        if (editFirst) {
            assertThat(outcomes.getLast().completed()).isTrue();
            assertThat(after.details()).isEqualTo(changed);
            assertThat(after.notifications()).filteredOn(n -> n.type() == NotificationType.EVENT_UPDATED).hasSize(1);
        } else {
            assertThat(outcomes.getLast().failure()).contains("cancelled");
            assertThat(after.details().title()).isEqualTo(event.getTitle());
            assertThat(after.notifications()).hasSize(1);
        }
    }

    private void addParticipation(long userId, ParticipationStatus status, int signupOrder) {
        transaction.executeWithoutResult(ignored -> {
            Participates participation = new Participates();
            participation.setEvent(eventRepository.findById(event.getId()).orElseThrow());
            participation.setUserId(userId);
            participation.setStatus(status);
            participatesRepository.saveAndFlush(participation);
            // @PrePersist assigns now, so seed the required order explicitly in the database.
            jdbc.update("UPDATE participates SET signup_time = ? WHERE id = ?",
                    SIGNUP_START.plusMinutes(signupOrder), participation.getId());
        });
    }

    private EventDetails detailsWithCapacity(int capacity) {
        return new EventDetails(event.getTitle(), event.getShortDescription(), event.getLongDescription(),
                event.getLocation(), capacity, event.getDateTime());
    }

    private PersistedState readState() {
        return transaction.execute(ignored -> {
            Event persisted = eventRepository.findByIdWithHostIds(event.getId()).orElseThrow();
            List<ParticipationState> participations = participatesRepository.findByEvent_IdAndStatusIn(event.getId(),
                            List.of(ParticipationStatus.values())).stream()
                    .map(p -> new ParticipationState(p.getId(), p.getUserId(), p.getStatus(), p.getSignupTime()))
                    .sorted(java.util.Comparator.comparing(ParticipationState::id)).toList();
            List<NotificationState> notifications = notificationRepository.findAll().stream()
                    .filter(n -> n.getEvent().getId().equals(event.getId()))
                    .map(n -> new NotificationState(n.getId(), n.getUserId(), n.getEvent().getId(), n.getType(),
                            n.getCreatedAt(), n.isRead()))
                    .sorted(java.util.Comparator.comparing(NotificationState::id)).toList();
            return new PersistedState(persisted.getId(),
                    new EventDetails(persisted.getTitle(), persisted.getShortDescription(), persisted.getLongDescription(),
                            persisted.getLocation(), persisted.getMaxParticipants(), persisted.getDateTime()),
                    Set.copyOf(persisted.getHostIds()), persisted.getStatus(), participations, notifications);
        });
    }

    private List<Outcome> runContendingTransactions(Runnable first, Runnable second) throws Exception {
        CountDownLatch locked = new CountDownLatch(1);
        CountDownLatch contenderEntered = new CountDownLatch(1);
        AtomicInteger contenderPid = new AtomicInteger();
        ExecutorService executor = Executors.newFixedThreadPool(2);
        try {
            Future<Outcome> firstResult = executor.submit(() -> {
                transaction.executeWithoutResult(ignored -> {
                    jdbc.execute("SET LOCAL lock_timeout = '5s'");
                    eventRepository.findByIdForUpdate(event.getId()).orElseThrow();
                    int ownerPid = jdbc.queryForObject("SELECT pg_backend_pid()", Integer.class);
                    locked.countDown();
                    await(contenderEntered);
                    awaitBlockedBy(contenderPid.get(), ownerPid);
                    first.run();
                });
                return new Outcome(true, null);
            });
            Future<Outcome> secondResult = executor.submit(() -> {
                await(locked);
                try {
                    transaction.executeWithoutResult(ignored -> {
                        jdbc.execute("SET LOCAL lock_timeout = '5s'");
                        contenderPid.set(jdbc.queryForObject("SELECT pg_backend_pid()", Integer.class));
                        contenderEntered.countDown();
                        second.run();
                    });
                    return new Outcome(true, null);
                } catch (IllegalStateException expectedConflict) {
                    return new Outcome(false, expectedConflict.getMessage());
                }
            });
            return List.of(firstResult.get(10, TimeUnit.SECONDS), secondResult.get(10, TimeUnit.SECONDS));
        } finally {
            executor.shutdownNow();
            assertThat(executor.awaitTermination(5, TimeUnit.SECONDS)).isTrue();
        }
    }

    private void awaitBlockedBy(int contenderPid, int ownerPid) {
        long deadline = System.nanoTime() + TimeUnit.SECONDS.toNanos(4);
        do {
            Boolean blocked = jdbc.queryForObject("SELECT ? = ANY(pg_blocking_pids(?))", Boolean.class,
                    ownerPid, contenderPid);
            if (Boolean.TRUE.equals(blocked)) {
                return;
            }
            Thread.yield();
        } while (System.nanoTime() < deadline);
        throw new AssertionError("The competing request never waited for the event row lock");
    }

    private static void await(CountDownLatch latch) {
        try {
            assertThat(latch.await(5, TimeUnit.SECONDS)).as("concurrent transaction reached its checkpoint").isTrue();
        } catch (InterruptedException interrupted) {
            Thread.currentThread().interrupt();
            throw new AssertionError(interrupted);
        }
    }

    private record PersistedState(Long id, EventDetails details, Set<Long> hosts, EventStatus status,
                                  List<ParticipationState> participations, List<NotificationState> notifications) {}
    private record ParticipationState(Long id, Long userId, ParticipationStatus status, LocalDateTime signupTime) {}
    private record NotificationState(Long id, Long userId, Long eventId, NotificationType type,
                                     LocalDateTime createdAt, boolean read) {}
    private record Outcome(boolean completed, String failure) {}
}
