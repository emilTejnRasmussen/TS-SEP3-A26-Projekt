package dk.kin.eventserver.integration;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.integration.config.TestDatabaseConfiguration;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.repositories.ParticipatesRepository;
import dk.kin.eventserver.services.ParticipationService;

import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.context.annotation.Import;

import java.time.LocalDateTime;
import java.util.List;
import java.util.Set;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.TimeUnit;

import static org.assertj.core.api.Assertions.assertThat;

@SpringBootTest(properties = {"spring.grpc.server.port=0"})
@Import(TestDatabaseConfiguration.class)
class ParticipationConcurrencyIntegrationTest {

    private static final Long USER_A = 10L;
    private static final Long USER_B = 20L;
    private static final Long HOST_ID = 99L;

    @Autowired
    private ParticipationService participationService;

    @Autowired
    private EventRepository eventRepository;

    @Autowired
    private ParticipatesRepository participatesRepository;

    private Event event;

    @BeforeEach
    void setUp() {
        participatesRepository.deleteAll();
        eventRepository.deleteAll();

        event = new Event();
        event.setTitle("Concurrency test");
        event.setShortDescription("Test description");
        event.setLongDescription("Test description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(1);
        event.setDateTime(LocalDateTime.now().plusDays(1));
        event.setHostIds(Set.of(HOST_ID));

        event = eventRepository.saveAndFlush(event);
    }

    @Test
    void onlyOneUserGetsLastAvailableSpot() throws Exception {

        ExecutorService executor = Executors.newFixedThreadPool(2);

        CountDownLatch ready = new CountDownLatch(2);
        CountDownLatch start = new CountDownLatch(1);

        try {
            Future<ParticipationStatus> resultA =
                    executor.submit(() -> {
                        ready.countDown();
                        start.await();

                        return participationService.joinEvent(
                                event.getId(), USER_A
                        );
                    });

            Future<ParticipationStatus> resultB =
                    executor.submit(() -> {
                        ready.countDown();
                        start.await();

                        return participationService.joinEvent(
                                event.getId(), USER_B
                        );
                    });

            // Wait until both threads are ready.
            assertThat(ready.await(5, TimeUnit.SECONDS)).isTrue();

            // Release both threads at approximately the same time.
            start.countDown();

            ParticipationStatus statusA =
                    resultA.get(10, TimeUnit.SECONDS);

            ParticipationStatus statusB =
                    resultB.get(10, TimeUnit.SECONDS);

            // Exactly one user gets the available spot.
            assertThat(List.of(statusA, statusB))
                    .containsExactlyInAnyOrder(
                            ParticipationStatus.SIGNED_UP,
                            ParticipationStatus.WAITING_LIST
                    );

            // Verify the actual database state.
            Participates participationA =
                    participatesRepository
                            .findByEvent_IdAndUserId(event.getId(), USER_A)
                            .orElseThrow();

            Participates participationB =
                    participatesRepository
                            .findByEvent_IdAndUserId(event.getId(), USER_B)
                            .orElseThrow();

            assertThat(List.of(
                    participationA.getStatus(),
                    participationB.getStatus()
            )).containsExactlyInAnyOrder(
                    ParticipationStatus.SIGNED_UP,
                    ParticipationStatus.WAITING_LIST
            );

            assertThat(participatesRepository.countByEvent_IdAndStatus(
                    event.getId(), ParticipationStatus.SIGNED_UP
            )).isEqualTo(1);

        } finally {
            executor.shutdownNow();
        }
    }
}