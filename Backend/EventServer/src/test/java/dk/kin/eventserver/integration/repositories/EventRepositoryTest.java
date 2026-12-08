package dk.kin.eventserver.integration.repositories;

import dk.kin.eventserver.integration.config.TestDatabaseConfiguration;
import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.repositories.EventRepository;
import jakarta.persistence.EntityManager;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.data.jpa.test.autoconfigure.DataJpaTest;
import org.springframework.boot.jdbc.test.autoconfigure.AutoConfigureTestDatabase;
import org.springframework.context.annotation.Import;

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
class EventRepositoryTest {

    @Autowired
    private EventRepository eventRepository;

    @Autowired
    private EntityManager entityManager;

    @Nested
    @DisplayName("findByHostIdsContaining")
    class FindByHostIdsContaining {

        @Nested
        @DisplayName("Given no events")
        class GivenNoEvents {

            @Test
            @DisplayName("Returns an empty list")
            void returnsEmptyList() {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(1L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given one event with one host")
        class GivenOneEvent {

            private Event event;

            @BeforeEach
            void setUp() {
                event = persistEvent(1L);
            }

            @Test
            @DisplayName("Returns the event when the host matches")
            void returnsMatchingEvent() {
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
            void returnsEmptyListForNonMatchingHost() {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(2L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given one event with multiple hosts")
        class GivenEventWithMultipleHosts {

            private Event event;

            @BeforeEach
            void setUp() {
                event = persistEvent(1L, 2L, 3L);
            }

            @Test
            @DisplayName("Returns the event for every associated host")
            void returnsEventForEveryHost() {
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
            void excludesUnrelatedHost() {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(4L);

                // Assert
                assertThat(result).isEmpty();
            }
        }

        @Nested
        @DisplayName("Given multiple events with different hosts")
        class GivenMultipleEvents {

            private Event firstEvent;
            private Event secondEvent;
            private Event thirdEvent;

            @BeforeEach
            void setUp() {
                firstEvent = persistEvent(1L);
                secondEvent = persistEvent(1L, 2L);
                thirdEvent = persistEvent(3L);
            }

            @Test
            @DisplayName("Returns all matching events and excludes unrelated events")
            void returnsAllMatchingEvents() {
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
            void returnsOnlyCoHostedEvent() {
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
            void returnsIndependentlyHostedEvent() {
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
            void returnsEmptyListForUnknownHost() {
                // Act
                List<Event> result =
                        eventRepository.findByHostIdsContaining(99L);

                // Assert
                assertThat(result).isEmpty();
            }
        }
    }

    private Event persistEvent(Long... hostIds) {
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
}