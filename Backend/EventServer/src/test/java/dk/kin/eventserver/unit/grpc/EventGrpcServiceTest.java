package dk.kin.eventserver.unit.grpc;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.EventDetails;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.exceptions.EventNotFoundException;
import dk.kin.eventserver.exceptions.ForbiddenOperationException;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.ParticipationService;
import dk.kin.eventserver.grpc.*;

import io.grpc.Status;
import io.grpc.stub.StreamObserver;
import jakarta.validation.ConstraintViolationException;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.CsvSource;
import org.mockito.ArgumentCaptor;
import org.mockito.Captor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.test.util.ReflectionTestUtils;
import org.springframework.data.domain.Page;
import org.springframework.data.domain.PageImpl;
import org.springframework.data.domain.PageRequest;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.Optional;

import static org.assertj.core.api.Assertions.*;
import static org.junit.jupiter.api.Assertions.assertAll;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
class EventGrpcServiceTest
{

    @Mock
    private EventService eventService;

    @Mock
    private StreamObserver<EventResponse> createObserver;

    @Mock
    private StreamObserver<EventResponse> cancelObserver;

    @Mock
    private StreamObserver<EventListResponse> listObserver;

    @Mock
    private StreamObserver<BrowseEventsResponse> browseObserver;

    @Captor
    private ArgumentCaptor<BrowseEventsResponse> browseResponseCaptor;

    @Mock
    private ParticipationService participationService;

    @Mock
    private StreamObserver<EventDetailsResponse> detailsObserver;

    @Mock
    private StreamObserver<EventResponse> updateObserver;

    @InjectMocks
    private EventGrpcService grpcService;

    @Captor
    private ArgumentCaptor<Event> eventCaptor;

    @Captor
    private ArgumentCaptor<EventResponse> eventResponseCaptor;

    @Captor
    private ArgumentCaptor<EventListResponse> listResponseCaptor;

    @Captor
    private ArgumentCaptor<Throwable> errorCaptor;

    @Captor
    private ArgumentCaptor<EventDetailsResponse> detailsResponseCaptor;


    @Nested
    @DisplayName("cancelEvent")
    class CancelEvent
    {

        private static final long EVENT_ID = 1L;
        private static final long USER_ID = 1L;

        private CancelEventRequest request;

        @BeforeEach
        void setUp()
        {
            request = CancelEventRequest.newBuilder()
                    .setEventId(EVENT_ID)
                    .setUserId(USER_ID)
                    .build();
        }

        @Nested
        class GivenValidRequest
        {

            @Test
            void returnsCancelledEventAndCompletesStream()
            {
                Event event = createEvent(EVENT_ID);
                event.cancel();

                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenReturn(event);

                grpcService.cancelEvent(request, cancelObserver);

                verify(cancelObserver)
                        .onNext(eventResponseCaptor.capture());

                EventResponse response =
                        eventResponseCaptor.getValue();

                assertAll(
                        () -> assertThat(response.getId())
                                .isEqualTo(EVENT_ID),

                        () -> assertThat(response.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_CANCELLED),

                        () -> assertThat(response.getTitle())
                                .isEqualTo(event.getTitle()),

                        () -> assertThat(response.getHostIdsList())
                                .containsExactlyInAnyOrder(1L, 2L),

                        () -> verify(eventService)
                                .cancelEvent(EVENT_ID, USER_ID),

                        () -> verify(cancelObserver).onCompleted(),

                        () -> verify(cancelObserver, never())
                                .onError(any())
                );
            }
        }

        @Nested
        class GivenInvalidRequest
        {

            @Test
            void rejectsZeroEventId()
            {
                assertInvalidRequest(
                        request.toBuilder()
                                .setEventId(0L)
                                .build());
            }

            @Test
            void rejectsNegativeEventId()
            {
                assertInvalidRequest(
                        request.toBuilder()
                                .setEventId(-1L)
                                .build());
            }

            @Test
            void rejectsZeroUserId()
            {
                assertInvalidRequest(
                        request.toBuilder()
                                .setUserId(0L)
                                .build());
            }

            @Test
            void rejectsNegativeUserId()
            {
                assertInvalidRequest(
                        request.toBuilder()
                                .setUserId(-1L)
                                .build());
            }

            private void assertInvalidRequest(
                    CancelEventRequest invalidRequest)
            {

                grpcService.cancelEvent(
                        invalidRequest, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.INVALID_ARGUMENT);

                verifyNoInteractions(eventService);
            }
        }

        @Nested
        class GivenServiceFailure
        {

            @Test
            void mapsMissingEventToNotFound()
            {
                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenThrow(new EventNotFoundException(EVENT_ID));

                grpcService.cancelEvent(request, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.NOT_FOUND);
            }

            @Test
            void mapsNonHostToPermissionDenied()
            {
                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenThrow(new ForbiddenOperationException("Only event hosts can cancel an event"));

                grpcService.cancelEvent(request, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.PERMISSION_DENIED);
            }

            @Test
            void mapsStartedEventToFailedPrecondition()
            {
                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenThrow(new IllegalStateException("Event has already started"));

                grpcService.cancelEvent(request, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.FAILED_PRECONDITION);
            }

            @Test
            void mapsCancelledEventToFailedPrecondition()
            {
                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenThrow(new IllegalStateException("Event is already cancelled"));

                grpcService.cancelEvent(request, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.FAILED_PRECONDITION);
            }

            @Test
            void mapsUnexpectedExceptionToInternal()
            {
                when(eventService.cancelEvent(EVENT_ID, USER_ID))
                        .thenThrow(new RuntimeException("Database failure"));

                grpcService.cancelEvent(request, cancelObserver);

                assertError(
                        cancelObserver,
                        Status.Code.INTERNAL);
            }
        }
    }

    @Nested
    @DisplayName("createEvent")
    class CreateEvent
    {

        private CreateEventRequest request;

        @BeforeEach
        void setUp()
        {
            request = createValidRequest();
        }

        @Nested
        class GivenValidRequest
        {

            @Test
            void mapsRequestToEventCorrectly()
            {
                Event savedEvent = createEvent(1L);

                when(eventService.createEvent(any(Event.class)))
                        .thenReturn(savedEvent);

                grpcService.createEvent(request, createObserver);

                verify(eventService)
                        .createEvent(eventCaptor.capture());

                Event event = eventCaptor.getValue();

                assertAll(
                        () -> assertThat(event.getTitle())
                                .isEqualTo(request.getTitle()),

                        () -> assertThat(event.getShortDescription())
                                .isEqualTo(request.getShortDescription()),

                        () -> assertThat(event.getLongDescription())
                                .isEqualTo(request.getLongDescription()),

                        () -> assertThat(event.getLocation())
                                .isEqualTo(request.getLocation()),

                        () -> assertThat(event.getMaxParticipants())
                                .isEqualTo(request.getMaxParticipants()),

                        () -> assertThat(event.getDateTime())
                                .isEqualTo(LocalDateTime.parse(
                                        request.getDateTime())),

                        () -> assertThat(event.getHostIds())
                                .containsExactlyInAnyOrder(1L, 2L)
                );
            }

            @Test
            void returnsMappedResponseAndCompletesStream()
            {
                Event savedEvent = createEvent(1L);

                when(eventService.createEvent(any(Event.class)))
                        .thenReturn(savedEvent);

                grpcService.createEvent(request, createObserver);

                verify(createObserver)
                        .onNext(eventResponseCaptor.capture());

                EventResponse response = eventResponseCaptor.getValue();

                assertAll(
                        () -> assertThat(response.getId())
                                .isEqualTo(savedEvent.getId()),

                        () -> assertThat(response.getTitle())
                                .isEqualTo(savedEvent.getTitle()),

                        () -> assertThat(response.getShortDescription())
                                .isEqualTo(savedEvent.getShortDescription()),

                        () -> assertThat(response.getLongDescription())
                                .isEqualTo(savedEvent.getLongDescription()),

                        () -> assertThat(response.getLocation())
                                .isEqualTo(savedEvent.getLocation()),

                        () -> assertThat(response.getMaxParticipants())
                                .isEqualTo(savedEvent.getMaxParticipants()),

                        () -> assertThat(response.getDateTime())
                                .isEqualTo(savedEvent.getDateTime().toString()),

                        () -> assertThat(response.getHostIdsList())
                                .containsExactlyInAnyOrder(1L, 2L),

                        () -> verify(createObserver).onCompleted(),

                        () -> assertThat(response.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                        () -> verify(createObserver, never()).onError(any())
                );
            }
        }

        @Nested
        class GivenInvalidRequest
        {

            @Test
            void rejectsInvalidDateFormat()
            {
                request = request.toBuilder()
                        .setDateTime("invalid-date")
                        .build();

                grpcService.createEvent(request, createObserver);

                assertAll(
                        () -> assertError(
                                createObserver,
                                Status.Code.INVALID_ARGUMENT),

                        () -> verifyNoInteractions(eventService)
                );
            }

            @Test
            void rejectsEmptyHostCollection()
            {
                request = request.toBuilder()
                        .clearHostIds()
                        .build();

                grpcService.createEvent(request, createObserver);

                assertAll(
                        () -> assertError(
                                createObserver,
                                Status.Code.INVALID_ARGUMENT),

                        () -> verifyNoInteractions(eventService)
                );
            }
        }

        @Nested
        class GivenServiceFailure
        {

            @Test
            void mapsConstraintViolationToInvalidArgument()
            {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new ConstraintViolationException(
                                "Invalid event", Set.of()));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.INVALID_ARGUMENT);
            }

            @Test
            void mapsIllegalArgumentToInvalidArgument()
            {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new IllegalArgumentException(
                                "Invalid event"));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.INVALID_ARGUMENT);
            }

            @Test
            void mapsIllegalStateToFailedPrecondition()
            {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new IllegalStateException(
                                "Invalid state"));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.FAILED_PRECONDITION);
            }

            @Test
            void mapsUnexpectedExceptionToInternal()
            {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new RuntimeException(
                                "Database failure"));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.INTERNAL);
            }
        }
    }

    @Nested
    @DisplayName("browseEvents")
    class BrowseEvents
    {

        private BrowseEventsRequest request;

        @BeforeEach
        void setUp()
        {
            request = BrowseEventsRequest.newBuilder()
                    .setPage(0)
                    .setSize(20)
                    .build();
        }

        @Test
        void passesAbsentFiltersAsNull()
        {
            when(eventService.browseEvents(
                    0, 20, null, null, null))
                    .thenReturn(Page.empty());

            grpcService.browseEvents(request, browseObserver);

            verify(eventService).browseEvents(
                    0, 20, null, null, null);
        }

        @Test
        void passesOptionalFiltersToService()
        {
            LocalDateTime startsAfter =
                    LocalDateTime.of(2030, 1, 1, 17, 0);

            LocalDateTime startsBefore =
                    LocalDateTime.of(2030, 1, 2, 0, 0);

            request = request.toBuilder()
                    .setMaxParticipants(10)
                    .setStartsAfter(startsAfter.toString())
                    .setStartsBefore(startsBefore.toString())
                    .build();

            when(eventService.browseEvents(
                    0, 20, 10, startsAfter, startsBefore))
                    .thenReturn(Page.empty());

            grpcService.browseEvents(request, browseObserver);

            verify(eventService).browseEvents(
                    0, 20, 10, startsAfter, startsBefore);
        }

        @Test
        void mapsEventsAndPaginationMetadata()
        {
            Event event = createEvent(1L);

            Page<Event> events = new PageImpl<>(
                    List.of(event),
                    PageRequest.of(0, 1),
                    5
            );

            request = request.toBuilder()
                    .setSize(1)
                    .build();

            when(eventService.browseEvents(
                    0, 1, null, null, null))
                    .thenReturn(events);

            grpcService.browseEvents(request, browseObserver);

            verify(browseObserver)
                    .onNext(browseResponseCaptor.capture());

            BrowseEventsResponse response =
                    browseResponseCaptor.getValue();

            EventBrowseItem item = response.getEvents(0);

            assertAll(
                    () -> assertThat(response.getEventsCount())
                            .isEqualTo(1),

                    () -> assertThat(item.getId())
                            .isEqualTo(event.getId()),

                    () -> assertThat(item.getTitle())
                            .isEqualTo(event.getTitle()),

                    () -> assertThat(item.getShortDescription())
                            .isEqualTo(event.getShortDescription()),

                    () -> assertThat(item.getDateTime())
                            .isEqualTo(event.getDateTime().toString()),

                    () -> assertThat(item.getHostIdsList())
                            .containsExactlyInAnyOrder(1L, 2L),

                    () -> assertThat(response.getPage())
                            .isZero(),

                    () -> assertThat(response.getSize())
                            .isEqualTo(1),

                    () -> assertThat(response.getTotalElements())
                            .isEqualTo(5),

                    () -> assertThat(response.getTotalPages())
                            .isEqualTo(5),

                    () -> verify(browseObserver).onCompleted(),

                    () -> assertThat(item.getStatus())
                            .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                    () -> verify(browseObserver, never())
                            .onError(any())
            );
        }

        @ParameterizedTest
        @CsvSource({
                "10, 0, 10",
                "10, 4, 6",
                "10, 10, 0",
                "10, 12, 0"
        })
        void calculatesAvailableSpots(
                int maxParticipants,
                long participantCount,
                int expectedAvailableSpots)
        {
            Event event = createEvent(1L);
            event.setMaxParticipants(maxParticipants);

            when(eventService.browseEvents(
                    0, 20, null, null, null))
                    .thenReturn(new PageImpl<>(List.of(event)));

            when(participationService.getParticipantCount(event.getId()))
                    .thenReturn(participantCount);

            grpcService.browseEvents(request, browseObserver);

            verify(browseObserver)
                    .onNext(browseResponseCaptor.capture());

            EventBrowseItem item =
                    browseResponseCaptor.getValue().getEvents(0);

            assertAll(
                    () -> assertThat(item.getAvailableSpots())
                            .isEqualTo(expectedAvailableSpots),

                    () -> verify(participationService)
                            .getParticipantCount(event.getId()),

                    () -> verify(browseObserver).onCompleted(),

                    () -> verify(browseObserver, never())
                            .onError(any())
            );
        }

        @Test
        void returnsEmptyResponse()
        {
            when(eventService.browseEvents(
                    0, 20, null, null, null))
                    .thenReturn(
                            Page.empty(PageRequest.of(0, 20)));

            grpcService.browseEvents(request, browseObserver);

            verify(browseObserver)
                    .onNext(browseResponseCaptor.capture());

            BrowseEventsResponse response =
                    browseResponseCaptor.getValue();

            assertAll(
                    () -> assertThat(response.getEventsList())
                            .isEmpty(),

                    () -> assertThat(response.getTotalElements())
                            .isZero(),

                    () -> assertThat(response.getTotalPages())
                            .isZero(),

                    () -> verify(browseObserver).onCompleted()
            );
        }

        @Test
        void rejectsNegativePage()
        {
            assertInvalidRequest(
                    request.toBuilder().setPage(-1).build());
        }

        @Test
        void rejectsZeroPageSize()
        {
            assertInvalidRequest(
                    request.toBuilder().setSize(0).build());
        }

        @Test
        void rejectsExcessivePageSize()
        {
            assertInvalidRequest(
                    request.toBuilder().setSize(101).build());
        }

        @Test
        void rejectsInvalidMaxParticipants()
        {
            assertInvalidRequest(
                    request.toBuilder()
                            .setMaxParticipants(0)
                            .build());
        }

        @Test
        void rejectsInvalidDateFormat()
        {
            assertInvalidRequest(
                    request.toBuilder()
                            .setStartsAfter("invalid")
                            .build());
        }

        @Test
        void rejectsInvalidDateRange()
        {
            assertInvalidRequest(
                    request.toBuilder()
                            .setStartsAfter("2030-01-02T00:00:00")
                            .setStartsBefore("2030-01-01T17:00:00")
                            .build());
        }

        @Test
        void mapsUnexpectedExceptionToInternal()
        {
            when(eventService.browseEvents(
                    0, 20, null, null, null))
                    .thenThrow(
                            new RuntimeException("Database failure"));

            grpcService.browseEvents(request, browseObserver);

            assertError(browseObserver, Status.Code.INTERNAL);
        }

        private void assertInvalidRequest(
                BrowseEventsRequest invalidRequest)
        {

            grpcService.browseEvents(
                    invalidRequest, browseObserver);

            assertError(
                    browseObserver,
                    Status.Code.INVALID_ARGUMENT);

            verifyNoInteractions(eventService);
        }
    }

    @Nested
    @DisplayName("getManyEvents")
    class GetManyEvents
    {

        @Nested
        class GivenNoHostId
        {

            private GetManyEventsRequest request;

            @BeforeEach
            void setUp()
            {
                request = GetManyEventsRequest.newBuilder()
                        .build();
            }

            @Test
            void requestsAllEventsAndReturnsEmptyResponse()
            {
                when(eventService.getManyEvents(null))
                        .thenReturn(List.of());

                grpcService.getManyEvents(request, listObserver);

                verify(listObserver)
                        .onNext(listResponseCaptor.capture());

                assertAll(
                        () -> verify(eventService).getManyEvents(null),

                        () -> assertThat(listResponseCaptor.getValue()
                                .getEventsList()).isEmpty(),

                        () -> verify(listObserver).onCompleted(),

                        () -> verify(listObserver, never()).onError(any())
                );
            }
        }

        @Nested
        class GivenHostId
        {

            private GetManyEventsRequest request;

            @BeforeEach
            void setUp()
            {
                request = GetManyEventsRequest.newBuilder()
                        .setHostId(1L)
                        .build();
            }

            @Test
            void passesHostIdToService()
            {
                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of());

                grpcService.getManyEvents(request, listObserver);

                verify(eventService).getManyEvents(1L);
            }

            @Test
            void returnsEmptyResponseWhenNoEventsMatch()
            {
                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of());

                grpcService.getManyEvents(request, listObserver);

                verify(listObserver)
                        .onNext(listResponseCaptor.capture());

                assertAll(
                        () -> assertThat(listResponseCaptor.getValue()
                                .getEventsList()).isEmpty(),

                        () -> verify(listObserver).onCompleted(),

                        () -> verify(listObserver, never()).onError(any())
                );
            }

            @Test
            void mapsOneEventToOverview()
            {
                Event event = createEvent(1L);

                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of(event));

                grpcService.getManyEvents(request, listObserver);

                verify(listObserver)
                        .onNext(listResponseCaptor.capture());

                EventListResponse response = listResponseCaptor.getValue();

                assertThat(response.getEventsList()).hasSize(1);

                EventOverviewResponse overview = response.getEvents(0);

                assertAll(
                        () -> assertThat(overview.getId())
                                .isEqualTo(event.getId()),

                        () -> assertThat(overview.getTitle())
                                .isEqualTo(event.getTitle()),

                        () -> assertThat(overview.getShortDescription())
                                .isEqualTo(event.getShortDescription()),

                        () -> assertThat(overview.getLocation())
                                .isEqualTo(event.getLocation()),

                        () -> assertThat(overview.getDateTime())
                                .isEqualTo(event.getDateTime().toString()),

                        () -> assertThat(overview.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                        () -> verify(listObserver).onCompleted()
                );
            }

            @Test
            void mapsCancelledEventToOverview()
            {
                Event event = createEvent(1L);
                event.cancel();

                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of(event));

                grpcService.getManyEvents(request, listObserver);

                verify(listObserver)
                        .onNext(listResponseCaptor.capture());

                EventOverviewResponse overview =
                        listResponseCaptor.getValue().getEvents(0);

                assertAll(
                        () -> assertThat(overview.getId())
                                .isEqualTo(1L),

                        () -> assertThat(overview.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_CANCELLED),

                        () -> verify(listObserver).onCompleted(),

                        () -> verify(listObserver, never()).onError(any())
                );
            }

            @Test
            void mapsMultipleEvents()
            {
                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of(
                                createEvent(1L),
                                createEvent(2L),
                                createEvent(3L)
                        ));

                grpcService.getManyEvents(request, listObserver);

                verify(listObserver)
                        .onNext(listResponseCaptor.capture());

                assertAll(
                        () -> assertThat(listResponseCaptor.getValue()
                                .getEventsList())
                                .extracting(EventOverviewResponse::getId)
                                .containsExactly(1L, 2L, 3L),

                        () -> verify(listObserver).onCompleted()
                );
            }

            @Test
            void mapsUnexpectedExceptionToInternal()
            {
                when(eventService.getManyEvents(1L))
                        .thenThrow(new RuntimeException(
                                "Database failure"));

                grpcService.getManyEvents(request, listObserver);

                assertError(listObserver, Status.Code.INTERNAL);
            }
        }

        @Nested
        class GivenExplicitZeroHostId
        {

            @Test
            void distinguishesZeroFromAbsentHostId()
            {
                GetManyEventsRequest request =
                        GetManyEventsRequest.newBuilder()
                                .setHostId(0L)
                                .build();

                when(eventService.getManyEvents(0L))
                        .thenReturn(List.of());

                grpcService.getManyEvents(request, listObserver);

                verify(eventService).getManyEvents(0L);
            }
        }
    }

    @Nested
    @DisplayName("updateEvent")
    class UpdateEvent {

        private static final long EVENT_ID = 1L;
        private static final long USER_ID = 1L;

        private UpdateEventRequest request;
        private EventDetails details;

        @BeforeEach
        void setUp() {
            details = new EventDetails(
                    "Updated event",
                    "Updated short description",
                    "Updated long description",
                    "Aarhus",
                    20,
                    LocalDateTime.now().plusDays(2)
            );

            request = UpdateEventRequest.newBuilder()
                    .setEventId(EVENT_ID)
                    .setUserId(USER_ID)
                    .setTitle(details.title())
                    .setShortDescription(details.shortDescription())
                    .setLongDescription(details.longDescription())
                    .setLocation(details.location())
                    .setMaxParticipants(details.maxParticipants())
                    .setDateTime(details.dateTime().toString())
                    .build();
        }

        @Test
        void returnsUpdatedEventAndCompletesStream() {
            Event event = createEvent(EVENT_ID);
            event.updateDetails(details);

            when(eventService.updateEvent(EVENT_ID, USER_ID, details))
                    .thenReturn(event);

            grpcService.updateEvent(request, updateObserver);

            verify(updateObserver)
                    .onNext(eventResponseCaptor.capture());

            EventResponse response = eventResponseCaptor.getValue();

            assertAll(
                    () -> assertThat(response.getId())
                            .isEqualTo(EVENT_ID),

                    () -> assertThat(response.getTitle())
                            .isEqualTo(details.title()),

                    () -> assertThat(response.getShortDescription())
                            .isEqualTo(details.shortDescription()),

                    () -> assertThat(response.getLongDescription())
                            .isEqualTo(details.longDescription()),

                    () -> assertThat(response.getLocation())
                            .isEqualTo(details.location()),

                    () -> assertThat(response.getMaxParticipants())
                            .isEqualTo(details.maxParticipants()),

                    () -> assertThat(response.getDateTime())
                            .isEqualTo(details.dateTime().toString()),

                    () -> assertThat(response.getHostIdsList())
                            .containsExactlyInAnyOrder(1L, 2L),

                    () -> assertThat(response.getStatus())
                            .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                    () -> verify(eventService)
                            .updateEvent(EVENT_ID, USER_ID, details),

                    () -> verify(updateObserver).onCompleted(),

                    () -> verify(updateObserver, never()).onError(any())
            );
        }

        @Test
        void rejectsInvalidEventId() {
            assertInvalidRequest(
                    request.toBuilder().setEventId(0L).build()
            );
        }

        @Test
        void rejectsInvalidUserId() {
            assertInvalidRequest(
                    request.toBuilder().setUserId(0L).build()
            );
        }

        @Test
        void rejectsInvalidDateFormat() {
            assertInvalidRequest(
                    request.toBuilder().setDateTime("invalid").build()
            );
        }

        @Test
        void mapsMissingEventToNotFound() {
            assertServiceFailure(
                    new EventNotFoundException(EVENT_ID),
                    Status.Code.NOT_FOUND
            );
        }

        @Test
        void mapsNonHostToPermissionDenied() {
            assertServiceFailure(
                    new ForbiddenOperationException("User is not a host"),
                    Status.Code.PERMISSION_DENIED
            );
        }

        @Test
        void mapsInvalidDetailsToInvalidArgument() {
            assertServiceFailure(
                    new IllegalArgumentException("Invalid event details"),
                    Status.Code.INVALID_ARGUMENT
            );
        }

        @Test
        void mapsConstraintViolationToInvalidArgument() {
            assertServiceFailure(
                    new ConstraintViolationException(Set.of()),
                    Status.Code.INVALID_ARGUMENT
            );
        }

        @Test
        void mapsStartedEventToFailedPrecondition() {
            assertServiceFailure(
                    new IllegalStateException("Event has already started"),
                    Status.Code.FAILED_PRECONDITION
            );
        }

        @Test
        void mapsCancelledEventToFailedPrecondition() {
            assertServiceFailure(
                    new IllegalStateException("Event is cancelled"),
                    Status.Code.FAILED_PRECONDITION
            );
        }

        @Test
        void mapsInsufficientCapacityToFailedPrecondition() {
            assertServiceFailure(
                    new IllegalStateException("Insufficient capacity"),
                    Status.Code.FAILED_PRECONDITION
            );
        }

        @Test
        void mapsUnexpectedExceptionToInternal() {
            assertServiceFailure(
                    new RuntimeException("Database failure"),
                    Status.Code.INTERNAL
            );
        }

        private void assertInvalidRequest(
                UpdateEventRequest invalidRequest) {

            grpcService.updateEvent(invalidRequest, updateObserver);

            assertError(updateObserver, Status.Code.INVALID_ARGUMENT);

            verifyNoInteractions(eventService);
        }

        private void assertServiceFailure(
                RuntimeException exception,
                Status.Code expectedCode) {

            when(eventService.updateEvent(EVENT_ID, USER_ID, details))
                    .thenThrow(exception);

            grpcService.updateEvent(request, updateObserver);

            assertError(updateObserver, expectedCode);
        }
    }

    // --------------------------------------------------
    // getEventDetails
    // --------------------------------------------------

    @Nested
    @DisplayName("getEventDetails")
    class GetEventDetails {

        private GetEventDetailsRequest request;

        @BeforeEach
        void setUp() {
            request = GetEventDetailsRequest.newBuilder()
                    .setEventId(1L)
                    .build();
        }

        @Nested
        class GivenExistingEvent {

            @Test
            void returnsMappedEventDetails() {
                Event event = createEvent(1L);

                LocalDateTime signupTime1 =
                        LocalDateTime.parse("2026-12-01T10:00:00");

                LocalDateTime signupTime2 =
                        LocalDateTime.parse("2026-12-01T11:00:00");

                LocalDateTime signupTime3 =
                        LocalDateTime.parse("2026-12-01T12:00:00");

                LocalDateTime signupTime4 =
                        LocalDateTime.parse("2026-12-01T13:00:00");

                List<Participates> signedUpParticipations = List.of(
                        createParticipation(event, 10L, ParticipationStatus.SIGNED_UP, signupTime1),
                        createParticipation(event, 20L, ParticipationStatus.SIGNED_UP, signupTime2)
                );

                List<Participates> waitingListParticipations = List.of(
                        createParticipation(event, 30L, ParticipationStatus.WAITING_LIST, signupTime3),
                        createParticipation(event, 40L, ParticipationStatus.WAITING_LIST, signupTime4)
                );

                when(eventService.getEventById(1L))
                        .thenReturn(Optional.of(event));

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.SIGNED_UP))
                        .thenReturn(signedUpParticipations);

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.WAITING_LIST))
                        .thenReturn(waitingListParticipations);

                grpcService.getEventDetails(request, detailsObserver);

                verify(detailsObserver)
                        .onNext(detailsResponseCaptor.capture());

                EventDetailsResponse response =
                        detailsResponseCaptor.getValue();

                assertAll(
                        // Event fields
                        () -> assertThat(response.getEventId())
                                .isEqualTo(event.getId()),

                        () -> assertThat(response.getTitle())
                                .isEqualTo(event.getTitle()),

                        () -> assertThat(response.getShortDescription())
                                .isEqualTo(event.getShortDescription()),

                        () -> assertThat(response.getLongDescription())
                                .isEqualTo(event.getLongDescription()),

                        () -> assertThat(response.getLocation())
                                .isEqualTo(event.getLocation()),

                        () -> assertThat(response.getMaxParticipants())
                                .isEqualTo(event.getMaxParticipants()),

                        () -> assertThat(response.getDateTime())
                                .isEqualTo(event.getDateTime().toString()),

                        () -> assertThat(response.getHostIdsList())
                                .containsExactlyInAnyOrder(1L, 2L),

                        () -> assertThat(response.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                        // Participation fields
                        () -> assertThat(response.getParticipantCount())
                                .isEqualTo(2L),

                        // Signed-up users
                        () -> assertThat(response.getSignedUpUsersList())
                                .extracting(ParticipantDetails::getUserId)
                                .containsExactly(10L, 20L),

                        () -> assertThat(response.getSignedUpUsersList())
                                .extracting(ParticipantDetails::getSignupTime)
                                .containsExactly(
                                        signupTime1.toString(),
                                        signupTime2.toString()),

                        () -> assertThat(response.getSignedUpUsersList())
                                .allSatisfy(participant ->
                                        assertThat(participant.getPlaceOnWaitingList())
                                                .isZero()),

                        // Waiting-list users
                        () -> assertThat(response.getWaitingListUsersList())
                                .extracting(ParticipantDetails::getUserId)
                                .containsExactly(30L, 40L),

                        () -> assertThat(response.getWaitingListUsersList())
                                .extracting(ParticipantDetails::getSignupTime)
                                .containsExactly(
                                        signupTime3.toString(),
                                        signupTime4.toString()),

                        () -> assertThat(response.getWaitingListUsersList())
                                .extracting(ParticipantDetails::getPlaceOnWaitingList)
                                .containsExactly(1, 2),

                        // StreamObserver
                        () -> verify(detailsObserver).onCompleted(),

                        () -> verify(detailsObserver, never())
                                .onError(any())
                );

                verify(eventService).getEventById(1L);

                verify(participationService).getParticipationsByStatus(
                        1L, ParticipationStatus.SIGNED_UP);

                verify(participationService).getParticipationsByStatus(
                        1L, ParticipationStatus.WAITING_LIST);
            }

            @Test
            void returnsEmptyParticipationListsWhenNoUsersExist() {
                Event event = createEvent(1L);

                when(eventService.getEventById(1L))
                        .thenReturn(Optional.of(event));

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.SIGNED_UP))
                        .thenReturn(List.of());

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.WAITING_LIST))
                        .thenReturn(List.of());

                grpcService.getEventDetails(request, detailsObserver);

                verify(detailsObserver)
                        .onNext(detailsResponseCaptor.capture());

                EventDetailsResponse response =
                        detailsResponseCaptor.getValue();

                assertAll(
                        () -> assertThat(response.getParticipantCount())
                                .isZero(),

                        () -> assertThat(response.getSignedUpUsersList())
                                .isEmpty(),

                        () -> assertThat(response.getWaitingListUsersList())
                                .isEmpty(),

                        () -> assertThat(response.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_ACTIVE),

                        () -> verify(detailsObserver).onCompleted()
                );
            }

            @Test
            void returnsCancelledEventDetails() {
                Event event = createEvent(1L);
                event.cancel();

                when(eventService.getEventById(1L))
                        .thenReturn(Optional.of(event));

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.SIGNED_UP))
                        .thenReturn(List.of());

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.WAITING_LIST))
                        .thenReturn(List.of());

                grpcService.getEventDetails(request, detailsObserver);

                verify(detailsObserver)
                        .onNext(detailsResponseCaptor.capture());

                EventDetailsResponse response =
                        detailsResponseCaptor.getValue();

                assertAll(
                        () -> assertThat(response.getStatus())
                                .isEqualTo(EventStatus.EVENT_STATUS_CANCELLED),

                        () -> assertThat(response.getEventId())
                                .isEqualTo(event.getId()),

                        () -> verify(detailsObserver).onCompleted(),

                        () -> verify(detailsObserver, never()).onError(any())
                );
            }
        }

        @Nested
        class GivenNonExistingEvent {

            @Test
            void returnsNotFound() {
                when(eventService.getEventById(1L))
                        .thenReturn(Optional.empty());

                grpcService.getEventDetails(request, detailsObserver);

                assertError(
                        detailsObserver,
                        Status.Code.NOT_FOUND
                );

                verifyNoInteractions(participationService);
            }
        }

        @Nested
        class GivenServiceFailure {

            @Test
            void mapsUnexpectedExceptionToInternal() {
                Event event = createEvent(1L);

                when(eventService.getEventById(1L))
                        .thenReturn(Optional.of(event));

                when(participationService.getParticipationsByStatus(
                        1L, ParticipationStatus.SIGNED_UP))
                        .thenThrow(new RuntimeException("Database failure"));

                grpcService.getEventDetails(request, detailsObserver);

                assertError(
                        detailsObserver,
                        Status.Code.INTERNAL
                );
            }
        }
    }

    // --------------------------------------------------
    // Helpers
    // --------------------------------------------------

    private void assertError(
            StreamObserver<?> observer,
            Status.Code expectedCode)
    {

        verify(observer).onError(errorCaptor.capture());

        assertAll(
                () -> assertThat(Status.fromThrowable(
                        errorCaptor.getValue()).getCode())
                        .isEqualTo(expectedCode),

                () -> verify(observer, never()).onNext(any()),

                () -> verify(observer, never()).onCompleted()
        );
    }

    @Nested
    @DisplayName("getJoinedEvents")
    class GetJoinedEvents
    {

        @Test
        void passesUserIdToServiceAndMapsEvents()
        {
            GetJoinedEventsRequest request = GetJoinedEventsRequest.newBuilder()
                    .setUserId(7L)
                    .build();

            when(eventService.getJoinedEvents(7L))
                    .thenReturn(List.of(createEvent(1L), createEvent(2L)));

            grpcService.getJoinedEvents(request, listObserver);

            verify(listObserver).onNext(listResponseCaptor.capture());

            assertAll(
                    () -> verify(eventService).getJoinedEvents(7L),
                    () -> assertThat(listResponseCaptor.getValue().getEventsList())
                            .extracting(EventOverviewResponse::getId)
                            .containsExactly(1L, 2L),
                    () -> assertThat(listResponseCaptor.getValue().getEvents(0).getTitle())
                            .isEqualTo("Test event"),
                    () -> verify(listObserver).onCompleted(),
                    () -> verify(listObserver, never()).onError(any())
            );
        }

        @Test
        void returnsEmptyResponseWhenUserHasNotJoinedAnyEvents()
        {
            when(eventService.getJoinedEvents(7L)).thenReturn(List.of());

            grpcService.getJoinedEvents(
                    GetJoinedEventsRequest.newBuilder().setUserId(7L).build(),
                    listObserver);

            verify(listObserver).onNext(listResponseCaptor.capture());

            assertAll(
                    () -> assertThat(listResponseCaptor.getValue().getEventsList()).isEmpty(),
                    () -> verify(listObserver).onCompleted()
            );
        }

        @Test
        void rejectsNonPositiveUserId()
        {
            grpcService.getJoinedEvents(
                    GetJoinedEventsRequest.newBuilder().setUserId(0L).build(),
                    listObserver);

            verify(listObserver).onError(errorCaptor.capture());

            assertAll(
                    () -> assertThat(Status.fromThrowable(errorCaptor.getValue()).getCode())
                            .isEqualTo(Status.Code.INVALID_ARGUMENT),
                    () -> verifyNoInteractions(eventService),
                    () -> verify(listObserver, never()).onNext(any())
            );
        }

        @Test
        void returnsInternalWhenServiceFails()
        {
            when(eventService.getJoinedEvents(7L))
                    .thenThrow(new RuntimeException("Database down"));

            grpcService.getJoinedEvents(
                    GetJoinedEventsRequest.newBuilder().setUserId(7L).build(),
                    listObserver);

            verify(listObserver).onError(errorCaptor.capture());

            assertThat(Status.fromThrowable(errorCaptor.getValue()).getCode())
                    .isEqualTo(Status.Code.INTERNAL);
        }
    }

    @Nested
    @DisplayName("getWaitingListEvents")
    class GetWaitingListEvents
    {

        @Test
        void passesUserIdToServiceAndMapsEvents()
        {
            when(eventService.getWaitingListEvents(7L))
                    .thenReturn(List.of(createEvent(3L)));

            grpcService.getWaitingListEvents(
                    GetWaitingListEventsRequest.newBuilder().setUserId(7L).build(),
                    listObserver);

            verify(listObserver).onNext(listResponseCaptor.capture());

            assertAll(
                    () -> verify(eventService).getWaitingListEvents(7L),
                    () -> verify(eventService, never()).getJoinedEvents(any()),
                    () -> assertThat(listResponseCaptor.getValue().getEventsList())
                            .extracting(EventOverviewResponse::getId)
                            .containsExactly(3L),
                    () -> verify(listObserver).onCompleted(),
                    () -> verify(listObserver, never()).onError(any())
            );
        }

        @Test
        void rejectsNonPositiveUserId()
        {
            grpcService.getWaitingListEvents(
                    GetWaitingListEventsRequest.newBuilder().setUserId(-1L).build(),
                    listObserver);

            verify(listObserver).onError(errorCaptor.capture());

            assertAll(
                    () -> assertThat(Status.fromThrowable(errorCaptor.getValue()).getCode())
                            .isEqualTo(Status.Code.INVALID_ARGUMENT),
                    () -> verifyNoInteractions(eventService),
                    () -> verify(listObserver, never()).onNext(any())
            );
        }

        @Test
        void returnsInternalWhenServiceFails()
        {
            when(eventService.getWaitingListEvents(7L))
                    .thenThrow(new RuntimeException("Database down"));

            grpcService.getWaitingListEvents(
                    GetWaitingListEventsRequest.newBuilder().setUserId(7L).build(),
                    listObserver);

            verify(listObserver).onError(errorCaptor.capture());

            assertThat(Status.fromThrowable(errorCaptor.getValue()).getCode())
                    .isEqualTo(Status.Code.INTERNAL);
        }
    }

    private CreateEventRequest createValidRequest()
    {
        return CreateEventRequest.newBuilder()
                .setTitle("Test event")
                .setShortDescription("Short description")
                .setLongDescription("Long description")
                .setLocation("Aarhus")
                .setMaxParticipants(10)
                .setDateTime(
                        LocalDateTime.now().plusDays(1).toString())
                .addAllHostIds(List.of(1L, 2L))
                .build();
    }

    private Event createEvent(long id)
    {
        Event event = new Event();

        ReflectionTestUtils.setField(event, "id", id);

        event.setTitle("Test event");
        event.setShortDescription("Short description");
        event.setLongDescription("Long description");
        event.setLocation("Aarhus");
        event.setMaxParticipants(10);
        event.setDateTime(LocalDateTime.now().plusDays(1));
        event.setHostIds(new HashSet<>(Set.of(1L, 2L)));

        return event;
    }

    private Participates createParticipation(
            Event event,
            Long userId,
            ParticipationStatus status,
            LocalDateTime signupTime) {

        Participates participation = new Participates();

        participation.setEvent(event);
        participation.setUserId(userId);
        participation.setStatus(status);

        ReflectionTestUtils.setField(
                participation, "signupTime", signupTime);

        return participation;
    }
}
