
package dk.kin.eventserver.unit.services;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.EventField;
import dk.kin.eventserver.entities.EventStatus;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.repositories.EventRepository;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.NotificationService;
import dk.kin.eventserver.entities.NotificationType;
import dk.kin.eventserver.services.ParticipationService;
import dk.kin.eventserver.entities.ParticipationStatus;
import jakarta.validation.ConstraintViolation;
import jakarta.validation.ConstraintViolationException;
import jakarta.validation.Validator;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.EnumSource;
import org.junit.jupiter.params.provider.ValueSource;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.mockito.ArgumentCaptor;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageImpl;
import org.springframework.data.domain.Pageable;
import org.springframework.data.domain.Sort;
import org.springframework.data.jpa.domain.Specification;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.List;
import java.util.Optional;
import java.util.Set;

import static org.assertj.core.api.Assertions.*;
import static org.junit.jupiter.api.Assertions.assertAll;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
class EventServiceTest
{

    @Mock
    private EventRepository eventRepository;

    @Mock
    private Validator validator;

    @Mock
    private ConstraintViolation<Event> violation;

    @Mock
    private NotificationService notificationService;

    @Mock
    private ParticipationService participationService;

    @InjectMocks
    private EventService eventService;

    @Nested
    @DisplayName("createEvent")
    class CreateEvent
    {

        private Event event;

        @BeforeEach
        void setUp()
        {
            event = createValidEvent();
        }

        @Nested
        class GivenValidEvent
        {

            @BeforeEach
            void setUp()
            {
                when(validator.validate(event))
                        .thenReturn(Set.of());
            }

            @Test
            void savesAndReturnsEvent()
            {
                Event savedEvent = createValidEvent();

                when(eventRepository.save(event))
                        .thenReturn(savedEvent);

                Event result = eventService.createEvent(event);

                assertAll(
                        () -> assertThat(result).isSameAs(savedEvent),
                        () -> verify(validator).validate(event),
                        () -> verify(eventRepository).save(event)
                );
            }

            @Test
            void propagatesRepositoryFailure()
            {
                RuntimeException failure =
                        new RuntimeException("Database failure");

                when(eventRepository.save(event))
                        .thenThrow(failure);

                assertThatThrownBy(() ->
                        eventService.createEvent(event))
                        .isSameAs(failure);
            }
        }

        @Nested
        class GivenValidationViolations
        {

            @BeforeEach
            void setUp()
            {
                when(violation.getPropertyPath())
                        .thenReturn(mock(jakarta.validation.Path.class));

                when(violation.getMessage())
                        .thenReturn("Invalid event");

                when(validator.validate(event))
                        .thenReturn(Set.of(violation));
            }

            @Test
            void rejectsInvalidEventWithoutSaving()
            {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                eventService.createEvent(event))
                                .isInstanceOf(ConstraintViolationException.class)
                                .satisfies(exception -> {
                                    var validationException =
                                            (ConstraintViolationException) exception;

                                    assertThat(validationException
                                            .getConstraintViolations())
                                            .containsExactly(violation);
                                }),

                        () -> verify(validator).validate(event),

                        () -> verifyNoInteractions(eventRepository)
                );
            }
        }

        @Nested
        class GivenInvalidDate
        {

            @BeforeEach
            void setUp()
            {
                when(validator.validate(event))
                        .thenReturn(Set.of());
            }

            @Test
            void rejectsDateInPast()
            {
                event.setDateTime(
                        LocalDateTime.now().minusDays(1));

                assertRejectedDate();
            }

            @Test
            void rejectsCurrentDateTime()
            {
                event.setDateTime(LocalDateTime.now());

                assertRejectedDate();
            }

            private void assertRejectedDate()
            {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                eventService.createEvent(event))
                                .isInstanceOf(IllegalArgumentException.class)
                                .hasMessage(
                                        "Event date must be in the future"),

                        () -> verifyNoInteractions(eventRepository)
                );
            }
        }
    }

    @Nested
    @DisplayName("getManyEvents")
    class GetManyEvents
    {

        @Nested
        class GivenNoHostId
        {

            @Test
            void returnsActiveEvents()
            {
                List<Event> events = List.of(
                        createValidEvent(),
                        createValidEvent()
                );

                when(eventRepository.findAll(any(Specification.class)))
                        .thenReturn(events);

                List<Event> result =
                        eventService.getManyEvents(null);

                assertAll(
                        () -> assertThat(result)
                                .containsExactlyElementsOf(events),

                        () -> verify(eventRepository).findAll(any(Specification.class)),

                        () -> verifyNoMoreInteractions(eventRepository)
                );
            }

            @Test
            void returnsEmptyListWhenNoEventsExist()
            {
                when(eventRepository.findAll(any(Specification.class)))
                        .thenReturn(List.of());

                List<Event> result = eventService.getManyEvents(null);

                assertAll(
                        () -> assertThat(result).isEmpty(),
                        () -> verify(eventRepository)
                                .findAll(any(Specification.class))
                );
            }
        }

        @Nested
        class GivenHostId
        {

            private static final long HOST_ID = 1L;

            @Test
            void returnsOneMatchingEvent()
            {
                List<Event> events =
                        List.of(createValidEvent());

                when(eventRepository.findByHostIdsContaining(HOST_ID))
                        .thenReturn(events);

                List<Event> result =
                        eventService.getManyEvents(HOST_ID);

                assertAll(
                        () -> assertThat(result)
                                .containsExactlyElementsOf(events),

                        () -> verify(eventRepository)
                                .findByHostIdsContaining(HOST_ID),

                        () -> verifyNoMoreInteractions(eventRepository)
                );
            }

            @Test
            void returnsMultipleMatchingEvents()
            {
                List<Event> events = List.of(
                        createValidEvent(),
                        createValidEvent()
                );

                when(eventRepository.findByHostIdsContaining(HOST_ID))
                        .thenReturn(events);

                List<Event> result =
                        eventService.getManyEvents(HOST_ID);

                assertAll(
                        () -> assertThat(result)
                                .containsExactlyElementsOf(events),

                        () -> verify(eventRepository)
                                .findByHostIdsContaining(HOST_ID)
                );
            }

            @Test
            void returnsEmptyListWhenNoEventsMatch()
            {
                when(eventRepository.findByHostIdsContaining(HOST_ID))
                        .thenReturn(List.of());

                List<Event> result =
                        eventService.getManyEvents(HOST_ID);

                assertAll(
                        () -> assertThat(result).isEmpty(),

                        () -> verify(eventRepository)
                                .findByHostIdsContaining(HOST_ID)
                );
            }
        }
    }

    @Nested
    @DisplayName("browseEvents")
    class BrowseEvents
    {

        @Test
        void passesCorrectPaginationAndSortingToRepository()
        {
            when(eventRepository.findAll(
                    any(Specification.class),
                    any(Pageable.class)))
                    .thenReturn(Page.empty());

            eventService.browseEvents(
                    1, 10, null, null, null);

            ArgumentCaptor<Pageable> pageableCaptor =
                    ArgumentCaptor.forClass(Pageable.class);

            verify(eventRepository).findAll(
                    any(Specification.class),
                    pageableCaptor.capture()
            );

            Pageable pageable = pageableCaptor.getValue();

            assertAll(
                    () -> assertThat(pageable.getPageNumber())
                            .isEqualTo(1),

                    () -> assertThat(pageable.getPageSize())
                            .isEqualTo(10),

                    () -> assertThat(pageable.getSort())
                            .isEqualTo(
                                    Sort.by("dateTime").ascending()
                                            .and(Sort.by("id").ascending())
                            )
            );
        }

        @Test
        void initializesHostsBeforeReturningEvents()
        {
            Event first = spy(createValidEvent());
            Event second = spy(createValidEvent());

            Page<Event> events = new PageImpl<>(
                    List.of(first, second));

            when(eventRepository.findAll(
                    any(Specification.class),
                    any(Pageable.class)))
                    .thenReturn(events);

            Page<Event> result = eventService.browseEvents(
                    0, 20, null, null, null);

            assertThat(result).isSameAs(events);

            verify(first).initializeHostIds();
            verify(second).initializeHostIds();
        }

        @Test
        void returnsEmptyPageWhenNoEventsMatch()
        {
            when(eventRepository.findAll(
                    any(Specification.class),
                    any(Pageable.class)))
                    .thenReturn(Page.empty());

            Page<Event> result = eventService.browseEvents(
                    0, 20, null, null, null);

            assertThat(result.getContent()).isEmpty();
        }

        @Test
        void propagatesRepositoryFailure()
        {
            RuntimeException failure =
                    new RuntimeException("Database failure");

            when(eventRepository.findAll(
                    any(Specification.class),
                    any(Pageable.class)))
                    .thenThrow(failure);

            assertThatThrownBy(() ->
                    eventService.browseEvents(
                            0, 20, null, null, null))
                    .isSameAs(failure);
        }
    }

    @Nested
    @DisplayName("cancelEvent")
    class CancelEvent
    {

        private static final long EVENT_ID = 1L;
        private static final long HOST_ID = 1L;
        private static final long CO_HOST_ID = 2L;
        private static final long NON_HOST_ID = 3L;

        private Event event;

        @BeforeEach
        void setUp()
        {
            event = createValidEvent();
        }

        @Nested
        class GivenActiveEvent
        {

            @BeforeEach
            void setUp()
            {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));
            }

            @Test
            void hostCanCancelEvent()
            {
                Event result = eventService.cancelEvent(EVENT_ID, HOST_ID);

                assertAll(
                        () -> assertThat(result).isSameAs(event),
                        () -> assertThat(result.getStatus())
                                .isEqualTo(EventStatus.CANCELLED),
                        () -> verify(eventRepository)
                                .findByIdForUpdate(EVENT_ID),
                        () -> verify(notificationService).notifyParticipants(
                                event, NotificationType.EVENT_CANCELLED, HOST_ID)
                );
            }

            @Test
            void coHostCanCancelEvent()
            {
                event.addHost(CO_HOST_ID);

                Event result = eventService.cancelEvent(EVENT_ID, CO_HOST_ID);

                assertThat(result.getStatus())
                        .isEqualTo(EventStatus.CANCELLED);
            }

            @Test
            void rejectsNonHost()
            {
                assertAll(
                        () -> assertThatThrownBy(() ->
                                eventService.cancelEvent(EVENT_ID, NON_HOST_ID))
                                .isInstanceOf(ForbiddenOperationException.class),

                        () -> assertThat(event.getStatus())
                                .isEqualTo(EventStatus.ACTIVE),

                        () -> verifyNoInteractions(notificationService)
                );
            }

            @Test
            void rejectsStartedEvent()
            {
                event.setDateTime(LocalDateTime.now().minusHours(1));

                assertAll(
                        () -> assertThatThrownBy(() ->
                                eventService.cancelEvent(EVENT_ID, HOST_ID))
                                .isInstanceOf(IllegalStateException.class)
                                .hasMessage("Event has already started"),

                        () -> assertThat(event.getStatus())
                                .isEqualTo(EventStatus.ACTIVE)
                );
            }

            @Test
            void rejectsEventStartingNow()
            {
                event.setDateTime(LocalDateTime.now());

                assertAll(
                        () -> assertThatThrownBy(() ->
                                eventService.cancelEvent(EVENT_ID, HOST_ID))
                                .isInstanceOf(IllegalStateException.class),

                        () -> assertThat(event.getStatus())
                                .isEqualTo(EventStatus.ACTIVE)
                );
            }
        }

        @Nested
        class GivenCancelledEvent
        {

            @Test
            void rejectsAlreadyCancelledEvent()
            {
                event.cancel();

                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.of(event));

                assertThatThrownBy(() ->
                        eventService.cancelEvent(EVENT_ID, HOST_ID))
                        .isInstanceOf(IllegalStateException.class)
                        .hasMessage("Event is already cancelled");
            }
        }

        @Nested
        class GivenMissingEvent
        {

            @Test
            void rejectsUnknownEvent()
            {
                when(eventRepository.findByIdForUpdate(EVENT_ID))
                        .thenReturn(Optional.empty());

                assertThatThrownBy(() ->
                        eventService.cancelEvent(EVENT_ID, HOST_ID))
                        .isInstanceOf(EventNotFoundException.class);
            }
        }

        @Test
        void propagatesRepositoryFailure()
        {
            RuntimeException failure =
                    new RuntimeException("Database failure");

            when(eventRepository.findByIdForUpdate(EVENT_ID))
                    .thenThrow(failure);

            assertThatThrownBy(() ->
                    eventService.cancelEvent(EVENT_ID, HOST_ID))
                    .isSameAs(failure);
        }
    }

    @Nested
    @DisplayName("updateEvent")
    class UpdateEvent {

        private static final long EVENT_ID = 1L;
        private static final long HOST_ID = 10L;

        private Event event;

        @BeforeEach
        void setUp() {
            event = new Event();
            event.setTitle("Original title");
            event.setShortDescription("Short description");
            event.setLongDescription("Long description");
            event.setLocation("Aarhus");
            event.setMaxParticipants(10);
            event.setDateTime(LocalDateTime.now().plusDays(2));
            event.setHostIds(Set.of(HOST_ID));
        }

        private EventDetails details(String title, int capacity) {
            return new EventDetails(
                    title,
                    event.getShortDescription(),
                    event.getLongDescription(),
                    event.getLocation(),
                    capacity,
                    event.getDateTime()
            );
        }

        private void mockExistingEvent() {
            when(eventRepository.findByIdForUpdate(EVENT_ID))
                    .thenReturn(Optional.of(event));
        }

        @Test
        void hostCanUpdateEvent() {
            mockExistingEvent();

            EventDetails details = details("Updated title", 10);

            when(validator.validate(details))
                    .thenReturn(Set.of());

            when(participationService.getParticipantCount(EVENT_ID))
                    .thenReturn(5L);

            Event result = eventService.updateEvent(
                    EVENT_ID, HOST_ID, details
            );

            assertAll(
                    () -> assertThat(result).isSameAs(event),
                    () -> assertThat(result.getTitle())
                            .isEqualTo("Updated title"),
                    () -> verify(notificationService)
                            .notifyParticipants(
                                    event,
                                    NotificationType.EVENT_UPDATED,
                                    HOST_ID
                            ),
                    () -> verify(participationService, never())
                            .promoteWaitingList(any(), anyLong())
            );
        }

        @Test
        void rejectsNonHost() {
            mockExistingEvent();

            assertThatThrownBy(() ->
                    eventService.updateEvent(
                            EVENT_ID, 99L, details("Updated title", 10)
                    ))
                    .isInstanceOf(ForbiddenOperationException.class);

            assertThat(event.getTitle())
                    .isEqualTo("Original title");

            verifyNoInteractions(
                    validator,
                    participationService,
                    notificationService
            );
        }

        @Test
        void rejectsMissingEvent() {
            when(eventRepository.findByIdForUpdate(EVENT_ID))
                    .thenReturn(Optional.empty());

            assertThatThrownBy(() ->
                    eventService.updateEvent(
                            EVENT_ID, HOST_ID, details("Updated title", 10)
                    ))
                    .isInstanceOf(EventNotFoundException.class);

            verifyNoInteractions(
                    participationService,
                    notificationService
            );
        }

        @Test
        void rejectsCancelledEvent() {
            mockExistingEvent();
            event.cancel();

            assertThatThrownBy(() ->
                    eventService.updateEvent(
                            EVENT_ID, HOST_ID, details("Updated title", 10)
                    ))
                    .isInstanceOf(IllegalStateException.class);

            verifyNoInteractions(
                    validator,
                    participationService,
                    notificationService
            );
        }

        @Test
        void rejectsInsufficientCapacity() {
            mockExistingEvent();

            EventDetails details = details("Updated title", 4);

            when(validator.validate(details))
                    .thenReturn(Set.of());

            when(participationService.getParticipantCount(EVENT_ID))
                    .thenReturn(5L);

            assertThatThrownBy(() ->
                    eventService.updateEvent(
                            EVENT_ID, HOST_ID, details
                    ))
                    .isInstanceOf(IllegalStateException.class);

            assertAll(
                    () -> assertThat(event.getMaxParticipants())
                            .isEqualTo(10),
                    () -> assertThat(event.getTitle())
                            .isEqualTo("Original title")
            );

            verify(participationService, never())
                    .promoteWaitingList(any(), anyLong());

            verifyNoInteractions(notificationService);
        }

        @Test
        void promotesWaitingListWhenCapacityIncreases() {
            mockExistingEvent();

            EventDetails details = details("Original title", 15);

            when(validator.validate(details))
                    .thenReturn(Set.of());

            when(participationService.getParticipantCount(EVENT_ID))
                    .thenReturn(10L);

            eventService.updateEvent(EVENT_ID, HOST_ID, details);

            assertThat(event.getMaxParticipants())
                    .isEqualTo(15);

            verify(participationService)
                    .promoteWaitingList(event, 5L);

            verify(notificationService)
                    .notifyParticipants(
                            event,
                            NotificationType.EVENT_UPDATED,
                            HOST_ID
                    );
        }

        @Test
        void doesNotNotifyWhenNothingChanged() {
            mockExistingEvent();

            EventDetails details = details("Original title", 10);

            when(validator.validate(details))
                    .thenReturn(Set.of());

            when(participationService.getParticipantCount(EVENT_ID))
                    .thenReturn(5L);

            eventService.updateEvent(EVENT_ID, HOST_ID, details);

            verifyNoInteractions(notificationService);

            verify(participationService, never())
                    .promoteWaitingList(any(), anyLong());
        }

        @Test
        void coHostCanReduceCapacityToExactlyTheRegisteredCount() {
            mockExistingEvent();
            event.addHost(20L);
            when(participationService.getParticipantCount(EVENT_ID)).thenReturn(5L);

            Event result = eventService.updateEvent(EVENT_ID, 20L, details("Original title", 5));

            assertThat(result.getMaxParticipants()).isEqualTo(5);
            assertThat(result.getHostIds()).containsExactlyInAnyOrder(HOST_ID, 20L);
            verify(notificationService).notifyParticipants(event, NotificationType.EVENT_UPDATED, 20L);
            verify(participationService, never()).promoteWaitingList(any(), anyLong());
        }

        @Test
        void rejectsStartedEventEvenWhenRequestedDateIsInTheFuture() {
            mockExistingEvent();
            EventDetails requested = details("Updated title", 10);
            event.setDateTime(LocalDateTime.now().minusDays(1));

            assertThatThrownBy(() -> eventService.updateEvent(EVENT_ID, HOST_ID, requested))
                    .isInstanceOf(IllegalStateException.class);

            assertThat(event.getTitle()).isEqualTo("Original title");
            verifyNoInteractions(validator, participationService, notificationService);
        }

        @ParameterizedTest
        @ValueSource(ints = {1, Integer.MAX_VALUE})
        void acceptsPositiveCapacityBoundaries(int capacity) {
            mockExistingEvent();

            eventService.updateEvent(EVENT_ID, HOST_ID, details("Original title", capacity));

            assertThat(event.getMaxParticipants()).isEqualTo(capacity);
            if (capacity > 10) {
                verify(participationService).promoteWaitingList(event, (long) capacity);
            } else {
                verify(participationService, never()).promoteWaitingList(any(), anyLong());
            }
        }

        @ParameterizedTest
        @EnumSource(EventField.class)
        void notifiesOnlyForRelevantFieldChanges(EventField field) {
            mockExistingEvent();
            EventDetails requested = new EventDetails(
                    field == EventField.TITLE ? "Changed" : event.getTitle(),
                    field == EventField.SHORT_DESCRIPTION ? "Changed" : event.getShortDescription(),
                    field == EventField.LONG_DESCRIPTION ? "Changed" : event.getLongDescription(),
                    field == EventField.LOCATION ? "Changed" : event.getLocation(),
                    field == EventField.MAX_PARTICIPANTS ? 9 : event.getMaxParticipants(),
                    field == EventField.DATE_TIME ? event.getDateTime().plusDays(1) : event.getDateTime());

            eventService.updateEvent(EVENT_ID, HOST_ID, requested);

            if (field == EventField.SHORT_DESCRIPTION || field == EventField.LONG_DESCRIPTION) {
                verifyNoInteractions(notificationService);
            } else {
                verify(notificationService).notifyParticipants(event, NotificationType.EVENT_UPDATED, HOST_ID);
            }
        }

        @ParameterizedTest
        @ValueSource(strings = {"title", "shortDescription", "location", "zeroCapacity", "negativeCapacity", "missingDate", "pastDate", "currentDate"})
        void rejectsInvalidDetailsUsingRealCreationValidationRules(String invalidField) {
            mockExistingEvent();
            EventDetails requested = new EventDetails(
                    invalidField.equals("title") ? " " : event.getTitle(),
                    invalidField.equals("shortDescription") ? " " : event.getShortDescription(),
                    event.getLongDescription(),
                    invalidField.equals("location") ? " " : event.getLocation(),
                    invalidField.equals("zeroCapacity") ? 0 : invalidField.equals("negativeCapacity") ? -1 : 10,
                    switch (invalidField) {
                        case "missingDate" -> null;
                        case "pastDate" -> LocalDateTime.now().minusDays(1);
                        case "currentDate" -> LocalDateTime.now();
                        default -> event.getDateTime();
                    });

            try (var factory = jakarta.validation.Validation.buildDefaultValidatorFactory()) {
                EventService validatedService = new EventService(
                        eventRepository, factory.getValidator(), notificationService, participationService);
                assertThatThrownBy(() -> validatedService.updateEvent(EVENT_ID, HOST_ID, requested))
                        .isInstanceOfAny(ConstraintViolationException.class, IllegalArgumentException.class);
            }

            assertThat(event.getTitle()).isEqualTo("Original title");
            assertThat(event.getMaxParticipants()).isEqualTo(10);
            verifyNoInteractions(participationService, notificationService);
        }
    }

    @Nested
    @DisplayName("getJoinedEvents")
    class GetJoinedEvents
    {

        @Test
        void returnsEventsTheUserIsSignedUpFor()
        {
            List<Event> events = List.of(createValidEvent(), createValidEvent());

            when(eventRepository.findByParticipant(7L, ParticipationStatus.SIGNED_UP))
                    .thenReturn(events);

            List<Event> result = eventService.getJoinedEvents(7L);

            assertAll(
                    () -> assertThat(result).containsExactlyElementsOf(events),
                    () -> verify(eventRepository)
                            .findByParticipant(7L, ParticipationStatus.SIGNED_UP),
                    () -> verifyNoMoreInteractions(eventRepository)
            );
        }

        @Test
        void returnsEmptyListWhenUserHasNotJoinedAnyEvents()
        {
            when(eventRepository.findByParticipant(7L, ParticipationStatus.SIGNED_UP))
                    .thenReturn(List.of());

            assertThat(eventService.getJoinedEvents(7L)).isEmpty();
        }
    }

    @Nested
    @DisplayName("getWaitingListEvents")
    class GetWaitingListEvents
    {

        @Test
        void returnsEventsTheUserIsOnTheWaitingListFor()
        {
            List<Event> events = List.of(createValidEvent());

            when(eventRepository.findByParticipant(7L, ParticipationStatus.WAITING_LIST))
                    .thenReturn(events);

            List<Event> result = eventService.getWaitingListEvents(7L);

            assertAll(
                    () -> assertThat(result).containsExactlyElementsOf(events),
                    () -> verify(eventRepository)
                            .findByParticipant(7L, ParticipationStatus.WAITING_LIST),
                    () -> verifyNoMoreInteractions(eventRepository)
            );
        }

        @Test
        void returnsEmptyListWhenUserIsNotOnAnyWaitingList()
        {
            when(eventRepository.findByParticipant(7L, ParticipationStatus.WAITING_LIST))
                    .thenReturn(List.of());

            assertThat(eventService.getWaitingListEvents(7L)).isEmpty();
        }
    }

    private Event createValidEvent()
    {
        Event event = new Event();

        event.setTitle("Test event");
        event.setShortDescription("Short description");
        event.setLongDescription("Long description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(1));
        event.setHostIds(new HashSet<>(Set.of(1L)));

        return event;
    }
}
