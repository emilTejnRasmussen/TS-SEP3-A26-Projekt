
package dk.kin.eventserver.unit.entities;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.EventField;
import dk.kin.eventserver.entities.EventStatus;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.Set;

import static org.assertj.core.api.Assertions.*;
import static org.junit.jupiter.api.Assertions.assertAll;

class EventTest {

    private Event event;

    @BeforeEach
    void setUp() {
        event = new Event();
    }

    @Nested
    @DisplayName("setHostIds")
    class SetHostIds {

        @Nested
        class GivenInvalidHosts {

            @Test
            void rejectsNullCollection() {
                assertThatThrownBy(() -> event.setHostIds(null))
                        .isInstanceOf(IllegalArgumentException.class);
            }

            @Test
            void rejectsEmptyCollection() {
                assertThatThrownBy(() ->
                        event.setHostIds(new HashSet<>()))
                        .isInstanceOf(IllegalArgumentException.class);
            }

            @Test
            void rejectsNullHost() {
                Set<Long> hosts = new HashSet<>();
                hosts.add(1L);
                hosts.add(null);

                assertThatThrownBy(() -> event.setHostIds(hosts))
                        .isInstanceOf(IllegalArgumentException.class);
            }
        }

        @Nested
        class GivenValidHosts {

            @Test
            void acceptsOneHost() {
                event.setHostIds(hosts(1L));

                assertThat(event.getHostIds())
                        .containsExactly(1L);
            }

            @Test
            void acceptsMultipleHosts() {
                event.setHostIds(hosts(1L, 2L, 3L));

                assertThat(event.getHostIds())
                        .containsExactlyInAnyOrder(1L, 2L, 3L);
            }

            @Test
            void replacesExistingHosts() {
                event.setHostIds(hosts(1L));
                event.setHostIds(hosts(2L, 3L));

                assertThat(event.getHostIds())
                        .containsExactlyInAnyOrder(2L, 3L);
            }

            @Test
            void createsDefensiveCopy() {
                Set<Long> input = hosts(1L, 2L);

                event.setHostIds(input);
                input.add(3L);

                assertThat(event.getHostIds())
                        .containsExactlyInAnyOrder(1L, 2L);
            }
        }
    }

    @Nested
    @DisplayName("addHost")
    class AddHost {

        @Nested
        class GivenOneExistingHost {

            @BeforeEach
            void setUp() {
                event.setHostIds(hosts(1L));
            }

            @Test
            void addsNewHost() {
                event.addHost(2L);

                assertThat(event.getHostIds())
                        .containsExactlyInAnyOrder(1L, 2L);
            }

            @Test
            void doesNotAddDuplicateHost() {
                event.addHost(1L);

                assertThat(event.getHostIds())
                        .containsExactly(1L);
            }

            @Test
            void rejectsNullHost() {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                event.addHost(null))
                                .isInstanceOf(
                                        IllegalArgumentException.class),

                        () -> assertThat(event.getHostIds())
                                .containsExactly(1L)
                );
            }
        }
    }

    @Nested
    @DisplayName("removeHost")
    class RemoveHost {

        @Nested
        class GivenOneHost {

            @BeforeEach
            void setUp() {
                event.setHostIds(hosts(1L));
            }

            @Test
            void rejectsRemovalOfLastHost() {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                event.removeHost(1L))
                                .isInstanceOf(IllegalStateException.class),

                        () -> assertThat(event.getHostIds())
                                .containsExactly(1L)
                );
            }
        }

        @Nested
        class GivenMultipleHosts {

            @BeforeEach
            void setUp() {
                event.setHostIds(hosts(1L, 2L));
            }

            @Test
            void removesExistingHost() {
                event.removeHost(2L);

                assertThat(event.getHostIds())
                        .containsExactly(1L);
            }

            @Test
            void rejectsUnrelatedHost() {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                event.removeHost(99L))
                                .isInstanceOf(
                                        IllegalArgumentException.class),

                        () -> assertThat(event.getHostIds())
                                .containsExactlyInAnyOrder(1L, 2L)
                );
            }

            @Test
            void rejectsNullHost() {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                event.removeHost(null))
                                .isInstanceOf(
                                        IllegalArgumentException.class),

                        () -> assertThat(event.getHostIds())
                                .containsExactlyInAnyOrder(1L, 2L)
                );
            }
        }
    }

    @Nested
    @DisplayName("getHostIds")
    class GetHostIds {

        @BeforeEach
        void setUp() {
            event.setHostIds(hosts(1L));
        }

        @Test
        void returnsUnmodifiableCollection() {
            assertAll(
                    () -> assertThatThrownBy(() ->
                            event.getHostIds().add(2L))
                            .isInstanceOf(
                                    UnsupportedOperationException.class),

                    () -> assertThat(event.getHostIds())
                            .containsExactly(1L)
            );
        }
    }

    @Nested
    @DisplayName("updateDetails")
    class UpdateDetails {

        private EventDetails originalDetails;

        @BeforeEach
        void setUp() {
            event.setTitle("Original title");
            event.setShortDescription("Short description");
            event.setLongDescription("Long description");
            event.setLocation("Aarhus");
            event.setMaxParticipants(10);
            event.setDateTime(LocalDateTime.now().plusDays(2));
            event.setHostIds(hosts(1L, 2L));

            originalDetails = currentDetails();
        }

        @Test
        void updatesAllEditableFields() {
            EventDetails details = new EventDetails(
                    "Updated title",
                    "Updated short description",
                    "Updated long description",
                    "Herning",
                    20,
                    event.getDateTime().plusDays(1)
            );

            Set<EventField> changedFields = event.updateDetails(details);

            assertAll(
                    () -> assertThat(currentDetails())
                            .isEqualTo(details),

                    () -> assertThat(changedFields)
                            .containsExactlyInAnyOrder(EventField.values()),

                    () -> assertThat(event.getHostIds())
                            .containsExactlyInAnyOrder(1L, 2L),

                    () -> assertThat(event.getStatus())
                            .isEqualTo(EventStatus.ACTIVE)
            );
        }

        @Test
        void returnsOnlyChangedFields() {
            EventDetails details = new EventDetails(
                    "Updated title",
                    originalDetails.shortDescription(),
                    originalDetails.longDescription(),
                    originalDetails.location(),
                    originalDetails.maxParticipants(),
                    originalDetails.dateTime()
            );

            Set<EventField> changedFields = event.updateDetails(details);

            assertAll(
                    () -> assertThat(changedFields)
                            .containsExactly(EventField.TITLE),

                    () -> assertThat(currentDetails())
                            .isEqualTo(details)
            );
        }

        @Test
        void returnsEmptySetWhenNothingChanged() {
            assertThat(event.updateDetails(originalDetails))
                    .isEmpty();
        }

        @Test
        void rejectsCancelledEvent() {
            event.cancel();

            assertAll(
                    () -> assertThatThrownBy(() ->
                            event.updateDetails(originalDetails))
                            .isInstanceOf(IllegalStateException.class),

                    () -> assertThat(currentDetails())
                            .isEqualTo(originalDetails)
            );
        }

        @Test
        void rejectsStartedEvent() {
            event.setDateTime(LocalDateTime.now().minusDays(1));

            EventDetails beforeUpdate = currentDetails();

            assertAll(
                    () -> assertThatThrownBy(() ->
                            event.updateDetails(originalDetails))
                            .isInstanceOf(IllegalStateException.class),

                    () -> assertThat(currentDetails())
                            .isEqualTo(beforeUpdate)
            );
        }

        @Test
        void rejectsRequestedDateInThePast() {
            EventDetails details = new EventDetails(
                    "Updated title",
                    originalDetails.shortDescription(),
                    originalDetails.longDescription(),
                    originalDetails.location(),
                    originalDetails.maxParticipants(),
                    LocalDateTime.now().minusDays(1)
            );

            assertAll(
                    () -> assertThatThrownBy(() ->
                            event.updateDetails(details))
                            .isInstanceOf(IllegalArgumentException.class),

                    () -> assertThat(currentDetails())
                            .isEqualTo(originalDetails)
            );
        }

        private EventDetails currentDetails() {
            return new EventDetails(
                    event.getTitle(),
                    event.getShortDescription(),
                    event.getLongDescription(),
                    event.getLocation(),
                    event.getMaxParticipants(),
                    event.getDateTime()
            );
        }
    }

    private Set<Long> hosts(Long... ids) {
        return new HashSet<>(Set.of(ids));
    }
}
