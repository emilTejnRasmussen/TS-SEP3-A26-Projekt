package dk.kin.eventserver.integration.repositories;

import dk.kin.eventserver.entities.EventStatus;
import dk.kin.eventserver.integration.config.TestDatabaseConfiguration;
import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.specifications.EventSpecifications;
import jakarta.persistence.EntityManager;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.data.jpa.test.autoconfigure.DataJpaTest;
import org.springframework.boot.jdbc.test.autoconfigure.AutoConfigureTestDatabase;
import org.springframework.context.annotation.Import;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageRequest;
import org.springframework.data.domain.Sort;
import org.springframework.data.jpa.domain.Specification;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.List;
import java.util.Set;

import static org.assertj.core.api.Assertions.assertThat;
import static org.junit.jupiter.api.Assertions.assertAll;

// MAKE sure docker is running :)

@DataJpaTest
@AutoConfigureTestDatabase(replace = AutoConfigureTestDatabase.Replace.NONE)
@Import(TestDatabaseConfiguration.class)
class EventRepositoryTest
{

    @Autowired
    private EventRepository eventRepository;

    @Autowired
    private EntityManager entityManager;

    @Nested
    @DisplayName("findByHostIdsContaining")
    class FindByHostIdsContaining
    {

        @Nested
        @DisplayName("Given no events")
        class GivenNoEvents
        {

            @Test
            @DisplayName("Returns an empty list")
            void returnsEmptyList()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(1L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given one event with one host")
        class GivenOneEvent
        {

            private Event event;

            @BeforeEach
            void setUp()
            {
                event = persistEvent(1L);
            }

            @Test
            @DisplayName("Returns the event when the host matches")
            void returnsMatchingEvent()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(1L);

                // Assert
                assertThat(result)
                        .extracting(Event::getId)
                        .containsExactly(event.getId());
            }

            @Test
            @DisplayName("Returns an empty list when the host does not match")
            void returnsEmptyListForNonMatchingHost()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(2L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given one event with multiple hosts")
        class GivenEventWithMultipleHosts
        {

            private Event event;

            @BeforeEach
            void setUp()
            {
                event = persistEvent(1L, 2L, 3L);
            }

            @Test
            @DisplayName("Returns the event for every associated host")
            void returnsEventForEveryHost()
            {
                // Act
                List<Event> firstResult = eventRepository.findByHostIdsContaining(1L);

                List<Event> secondResult = eventRepository.findByHostIdsContaining(2L);

                List<Event> thirdResult = eventRepository.findByHostIdsContaining(3L);

                // Assert
                assertAll(
                        () -> assertThat(firstResult)
                                .extracting(Event::getId)
                                .containsExactly(event.getId()),

                        () -> assertThat(secondResult)
                                .extracting(Event::getId)
                                .containsExactly(event.getId()),

                        () -> assertThat(thirdResult)
                                .extracting(Event::getId)
                                .containsExactly(event.getId())
                );
            }

            @Test
            @DisplayName("Does not return the event for an unrelated host")
            void excludesUnrelatedHost()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(4L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given multiple events with different hosts")
        class GivenMultipleEvents
        {

            private Event firstEvent;
            private Event secondEvent;
            private Event thirdEvent;

            @BeforeEach
            void setUp()
            {
                firstEvent = persistEvent(1L);
                secondEvent = persistEvent(1L, 2L);
                thirdEvent = persistEvent(3L);
            }

            @Test
            @DisplayName("Returns all matching events and excludes unrelated events")
            void returnsAllMatchingEvents()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(1L);

                // Assert
                assertThat(result)
                        .extracting(Event::getId)
                        .containsExactlyInAnyOrder(
                                firstEvent.getId(),
                                secondEvent.getId()
                        );
            }

            @Test
            @DisplayName("Returns only the event associated with the co-host")
            void returnsOnlyCoHostedEvent()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(2L);

                // Assert
                assertThat(result)
                        .extracting(Event::getId)
                        .containsExactly(secondEvent.getId());
            }

            @Test
            @DisplayName("Returns only the independently hosted event")
            void returnsIndependentlyHostedEvent()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(3L);

                // Assert
                assertThat(result)
                        .extracting(Event::getId)
                        .containsExactly(thirdEvent.getId());
            }

            @Test
            @DisplayName("Returns an empty list for an unknown host")
            void returnsEmptyListForUnknownHost()
            {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(99L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Browse events")
        class BrowseEvents
        {

            private final LocalDateTime now =
                    LocalDateTime.of(2030, 1, 1, 12, 0);

            private final Sort sort = Sort.by("dateTime").ascending()
                    .and(Sort.by("id").ascending());

            private Event pastEvent;
            private Event currentEvent;
            private Event firstEvent;
            private Event secondEvent;
            private Event largeEvent;
            private Event laterEvent;

            @BeforeEach
            void setUp()
            {
                laterEvent = persistBrowseEvent(now.plusDays(2), 8);
                pastEvent = persistBrowseEvent(now.minusHours(1), 5);
                largeEvent = persistBrowseEvent(now.plusHours(7), 20);
                currentEvent = persistBrowseEvent(now, 5);
                firstEvent = persistBrowseEvent(now.plusHours(5), 5);
                secondEvent = persistBrowseEvent(now.plusHours(6), 10);
            }

            @Test
            @DisplayName("Excludes past and current events")
            void returnsOnlyUpcomingEvents()
            {
                Page<Event> result = eventRepository.findAll(
                        EventSpecifications.upcoming(now),
                        PageRequest.of(0, 20, sort)
                );

                assertThat(result.getContent())
                        .extracting(Event::getId)
                        .containsExactly(
                                firstEvent.getId(),
                                secondEvent.getId(),
                                largeEvent.getId(),
                                laterEvent.getId()
                        );
            }

            @Test
            @DisplayName("Filters events by maximum participants")
            void returnsSmallGroups()
            {
                Specification<Event> spec =
                        EventSpecifications.upcoming(now)
                                .and(EventSpecifications.maxParticipants(10));

                Page<Event> result = eventRepository.findAll(
                        spec,
                        PageRequest.of(0, 20, sort)
                );

                assertThat(result.getContent())
                        .extracting(Event::getId)
                        .containsExactly(
                                firstEvent.getId(),
                                secondEvent.getId(),
                                laterEvent.getId()
                        );
            }

            @Test
            @DisplayName("Filters events by evening time range")
            void returnsEveningEvents()
            {
                Specification<Event> spec =
                        EventSpecifications.upcoming(now)
                                .and(EventSpecifications.startsAfter(
                                        now.toLocalDate().atTime(17, 0)))
                                .and(EventSpecifications.startsBefore(
                                        now.toLocalDate().plusDays(1)
                                                .atStartOfDay()));

                Page<Event> result = eventRepository.findAll(
                        spec,
                        PageRequest.of(0, 20, sort)
                );

                assertThat(result.getContent())
                        .extracting(Event::getId)
                        .containsExactly(
                                firstEvent.getId(),
                                secondEvent.getId(),
                                largeEvent.getId()
                        );
            }

            @Test
            @DisplayName("Combines date and participant filters")
            void combinesFilters()
            {
                Specification<Event> spec =
                        EventSpecifications.upcoming(now)
                                .and(EventSpecifications.maxParticipants(10))
                                .and(EventSpecifications.startsAfter(
                                        now.plusHours(5)))
                                .and(EventSpecifications.startsBefore(
                                        now.plusDays(1)));

                Page<Event> result = eventRepository.findAll(
                        spec,
                        PageRequest.of(0, 20, sort)
                );

                assertThat(result.getContent())
                        .extracting(Event::getId)
                        .containsExactly(
                                firstEvent.getId(),
                                secondEvent.getId()
                        );
            }

            @Test
            @DisplayName("Returns correct pagination metadata")
            void returnsPaginatedEvents()
            {
                Page<Event> result = eventRepository.findAll(
                        EventSpecifications.upcoming(now),
                        PageRequest.of(0, 2, sort)
                );

                assertAll(
                        () -> assertThat(result.getContent())
                                .extracting(Event::getId)
                                .containsExactly(
                                        firstEvent.getId(),
                                        secondEvent.getId()
                                ),

                        () -> assertThat(result.getTotalElements())
                                .isEqualTo(4),

                        () -> assertThat(result.getTotalPages())
                                .isEqualTo(2),

                        () -> assertThat(result.hasNext()).isTrue()
                );
            }

            @Test
            @DisplayName("Returns the remaining events on the second page")
            void returnsSecondPage()
            {
                Page<Event> result = eventRepository.findAll(
                        EventSpecifications.upcoming(now),
                        PageRequest.of(1, 2, sort)
                );

                assertAll(
                        () -> assertThat(result.getContent())
                                .extracting(Event::getId)
                                .containsExactly(
                                        largeEvent.getId(),
                                        laterEvent.getId()
                                ),

                        () -> assertThat(result.hasNext()).isFalse()
                );
            }

            @Test
            @DisplayName("Returns an empty page when no events match")
            void returnsEmptyPage()
            {
                Specification<Event> spec =
                        EventSpecifications.upcoming(now)
                                .and(EventSpecifications.maxParticipants(1));

                Page<Event> result = eventRepository.findAll(
                        spec,
                        PageRequest.of(0, 20, sort)
                );

                assertAll(
                        () -> assertThat(result.getContent()).isEmpty(),
                        () -> assertThat(result.getTotalElements()).isZero(),
                        () -> assertThat(result.getTotalPages()).isZero()
                );
            }

            @Test
            @DisplayName("Sorts events with identical start times by ID")
            void sortsByIdWhenStartTimesAreEqual()
            {
                Event first = persistBrowseEvent(now.plusDays(5), 5);
                Event second = persistBrowseEvent(now.plusDays(5), 5);

                Page<Event> result = eventRepository.findAll(
                        EventSpecifications.upcoming(now)
                                .and(EventSpecifications.startsAfter(
                                        now.plusDays(5))),
                        PageRequest.of(0, 20, sort)
                );

                assertThat(result.getContent())
                        .extracting(Event::getId)
                        .containsExactly(first.getId(), second.getId());
            }
        }
    }

    @Nested
    @DisplayName("Cancellation")
    class Cancellation {

        @Test
        void persistsCancelledStatus() {
            Event event = persistEvent(1L);

            Event managedEvent = eventRepository
                    .findByIdForUpdate(event.getId())
                    .orElseThrow();

            managedEvent.cancel();

            entityManager.flush();
            entityManager.clear();

            Event result = eventRepository
                    .findById(event.getId())
                    .orElseThrow();

            assertThat(result.getStatus())
                    .isEqualTo(EventStatus.CANCELLED);
        }

        @Test
        void excludesCancelledEventsFromPublicEvents() {
            Event activeEvent = persistEvent(1L);
            Event cancelledEvent = persistEvent(1L);

            Event managedEvent = eventRepository
                    .findByIdForUpdate(cancelledEvent.getId())
                    .orElseThrow();

            managedEvent.cancel();

            entityManager.flush();
            entityManager.clear();

            List<Event> result = eventRepository.findAll(
                    EventSpecifications.active()
            );

            assertThat(result)
                    .extracting(Event::getId)
                    .containsExactly(activeEvent.getId());
        }

        @Test
        void includesCancelledEventsInHostedEvents() {
            Event event = persistEvent(1L);

            Event managedEvent = eventRepository
                    .findByIdForUpdate(event.getId())
                    .orElseThrow();

            managedEvent.cancel();

            entityManager.flush();
            entityManager.clear();

            List<Event> result =
                    eventRepository.findByHostIdsContaining(1L);

            assertThat(result)
                    .extracting(Event::getStatus)
                    .containsExactly(EventStatus.CANCELLED);
        }

        @Test
        void excludesCancelledEventsFromBrowseResults() {
            Event activeEvent = persistEvent(1L);
            Event cancelledEvent = persistEvent(1L);

            Event managedEvent = eventRepository
                    .findByIdForUpdate(cancelledEvent.getId())
                    .orElseThrow();

            managedEvent.cancel();

            entityManager.flush();
            entityManager.clear();

            Page<Event> result = eventRepository.findAll(
                    EventSpecifications.upcoming(LocalDateTime.now())
                            .and(EventSpecifications.active()),
                    PageRequest.of(0, 20)
            );

            assertAll(
                    () -> assertThat(result.getContent())
                            .extracting(Event::getId)
                            .containsExactly(activeEvent.getId()),

                    () -> assertThat(result.getTotalElements())
                            .isEqualTo(1)
            );
        }
    }

    @Nested
    @DisplayName("findByParticipant")
    class FindByParticipant
    {

        @Test
        @DisplayName("Returns only events the user is signed up for")
        void returnsOnlySignedUpEventsForThatUser()
        {
            Event signedUp = persistEvent(1L);
            Event waitingList = persistEvent(1L);
            Event cancelledSignup = persistEvent(1L);
            Event otherUsersEvent = persistEvent(1L);

            persistParticipation(signedUp, 7L, ParticipationStatus.SIGNED_UP);
            persistParticipation(waitingList, 7L, ParticipationStatus.WAITING_LIST);
            persistParticipation(cancelledSignup, 7L, ParticipationStatus.CANCELLED);
            persistParticipation(otherUsersEvent, 8L, ParticipationStatus.SIGNED_UP);
            entityManager.flush();
            entityManager.clear();

            List<Event> result = eventRepository.findByParticipant(7L, ParticipationStatus.SIGNED_UP);

            assertThat(result)
                    .extracting(Event::getId)
                    .containsExactly(signedUp.getId());
        }

        @Test
        @DisplayName("Returns only events the user is on the waiting list for")
        void returnsOnlyWaitingListEventsForThatUser()
        {
            Event signedUp = persistEvent(1L);
            Event waitingList = persistEvent(1L);
            Event otherUsersWaitingList = persistEvent(1L);

            persistParticipation(signedUp, 7L, ParticipationStatus.SIGNED_UP);
            persistParticipation(waitingList, 7L, ParticipationStatus.WAITING_LIST);
            persistParticipation(otherUsersWaitingList, 8L, ParticipationStatus.WAITING_LIST);
            entityManager.flush();
            entityManager.clear();

            List<Event> result = eventRepository.findByParticipant(7L, ParticipationStatus.WAITING_LIST);

            assertThat(result)
                    .extracting(Event::getId)
                    .containsExactly(waitingList.getId());
        }

        @Test
        @DisplayName("Returns an empty list when the user has not joined any events")
        void returnsEmptyListWithoutParticipations()
        {
            persistEvent(1L);

            assertThat(eventRepository.findByParticipant(7L, ParticipationStatus.SIGNED_UP)).isEmpty();
        }

        private void persistParticipation(Event event, Long userId, ParticipationStatus status)
        {
            Participates participation = new Participates();
            participation.setEvent(entityManager.getReference(Event.class, event.getId()));
            participation.setUserId(userId);
            participation.setStatus(status);
            entityManager.persist(participation);
        }
    }

    private Event persistEvent(Long... hostIds)
    {
        Event event = new Event();

        event.setTitle("Test event");
        event.setShortDescription("Short description");
        event.setLongDescription("Long description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(1));
        event.setHostIds(new HashSet<>(Set.of(hostIds)));

        Event savedEvent = eventRepository.saveAndFlush(event);

        entityManager.clear();

        return savedEvent;
    }

    private Event persistBrowseEvent(
            LocalDateTime dateTime,
            int maxParticipants
    ) {
        Event event = new Event();

        event.setTitle("Test event");
        event.setShortDescription("Short description");
        event.setLongDescription("Long description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(maxParticipants);
        event.setDateTime(dateTime);
        event.setHostIds(new HashSet<>(Set.of(1L)));

        Event savedEvent = eventRepository.saveAndFlush(event);

        entityManager.clear();

        return savedEvent;
    }
}