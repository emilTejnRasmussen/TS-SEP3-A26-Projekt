package dk.kin.eventserver.unit.grpc;

import dk.kin.eventserver.entities.Event;
import dk.kin.eventserver.entities.Participates;
import dk.kin.eventserver.entities.ParticipationStatus;
import dk.kin.eventserver.grpc.*;
import dk.kin.eventserver.services.EventService;
import dk.kin.eventserver.services.ParticipationService;

import io.grpc.Status;
import io.grpc.stub.StreamObserver;
import jakarta.validation.ConstraintViolationException;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.DisplayName;
import org.junit.jupiter.api.Nested;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.mockito.ArgumentCaptor;
import org.mockito.Captor;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;
import org.springframework.test.util.ReflectionTestUtils;

import java.time.LocalDateTime;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.Optional;

import static org.assertj.core.api.Assertions.*;
import static org.junit.jupiter.api.Assertions.assertAll;
import static org.mockito.Mockito.*;

@ExtendWith(MockitoExtension.class)
class EventGrpcServiceTest {

    @Mock
    private EventService eventService;

    @Mock
    private StreamObserver<EventResponse> createObserver;

    @Mock
    private StreamObserver<EventListResponse> listObserver;

    @Mock
    private ParticipationService participationService;

    @Mock
    private StreamObserver<EventDetailsResponse> detailsObserver;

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
    @DisplayName("createEvent")
    class CreateEvent {

        private CreateEventRequest request;

        @BeforeEach
        void setUp() {
            request = createValidRequest();
        }

        @Nested
        class GivenValidRequest {

            @Test
            void mapsRequestToEventCorrectly() {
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
            void returnsMappedResponseAndCompletesStream() {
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

                        () -> verify(createObserver, never()).onError(any())
                );
            }
        }

        @Nested
        class GivenInvalidRequest {

            @Test
            void rejectsInvalidDateFormat() {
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
            void rejectsEmptyHostCollection() {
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
        class GivenServiceFailure {

            @Test
            void mapsConstraintViolationToInvalidArgument() {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new ConstraintViolationException(
                                "Invalid event", Set.of()));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.INVALID_ARGUMENT);
            }

            @Test
            void mapsIllegalArgumentToInvalidArgument() {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new IllegalArgumentException(
                                "Invalid event"));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.INVALID_ARGUMENT);
            }

            @Test
            void mapsIllegalStateToFailedPrecondition() {
                when(eventService.createEvent(any(Event.class)))
                        .thenThrow(new IllegalStateException(
                                "Invalid state"));

                grpcService.createEvent(request, createObserver);

                assertError(
                        createObserver,
                        Status.Code.FAILED_PRECONDITION);
            }

            @Test
            void mapsUnexpectedExceptionToInternal() {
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
    @DisplayName("getManyEvents")
    class GetManyEvents {

        @Nested
        class GivenNoHostId {

            private GetManyEventsRequest request;

            @BeforeEach
            void setUp() {
                request = GetManyEventsRequest.newBuilder()
                        .build();
            }

            @Test
            void requestsAllEventsAndReturnsEmptyResponse() {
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
        class GivenHostId {

            private GetManyEventsRequest request;

            @BeforeEach
            void setUp() {
                request = GetManyEventsRequest.newBuilder()
                        .setHostId(1L)
                        .build();
            }

            @Test
            void passesHostIdToService() {
                when(eventService.getManyEvents(1L))
                        .thenReturn(List.of());

                grpcService.getManyEvents(request, listObserver);

                verify(eventService).getManyEvents(1L);
            }

            @Test
            void returnsEmptyResponseWhenNoEventsMatch() {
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
            void mapsOneEventToOverview() {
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

                        () -> verify(listObserver).onCompleted()
                );
            }

            @Test
            void mapsMultipleEvents() {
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
            void mapsUnexpectedExceptionToInternal() {
                when(eventService.getManyEvents(1L))
                        .thenThrow(new RuntimeException(
                                "Database failure"));

                grpcService.getManyEvents(request, listObserver);

                assertError(listObserver, Status.Code.INTERNAL);
            }
        }

        @Nested
        class GivenExplicitZeroHostId {

            @Test
            void distinguishesZeroFromAbsentHostId() {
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
                        createParticipation(
                                10L, ParticipationStatus.SIGNED_UP, signupTime1),
                        createParticipation(
                                20L, ParticipationStatus.SIGNED_UP, signupTime2)
                );

                List<Participates> waitingListParticipations = List.of(
                        createParticipation(
                                30L, ParticipationStatus.WAITING_LIST, signupTime3),
                        createParticipation(
                                40L, ParticipationStatus.WAITING_LIST, signupTime4)
                );

                when(eventService.getEventById(1L))
                        .thenReturn(Optional.of(event));

                when(participationService.getParticipantCount(1L))
                        .thenReturn(2L);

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

                verify(participationService).getParticipantCount(1L);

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

                when(participationService.getParticipantCount(1L))
                        .thenReturn(0L);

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

                        () -> verify(detailsObserver).onCompleted()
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

                when(participationService.getParticipantCount(1L))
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
            Status.Code expectedCode) {

        verify(observer).onError(errorCaptor.capture());

        assertAll(
                () -> assertThat(Status.fromThrowable(
                        errorCaptor.getValue()).getCode())
                        .isEqualTo(expectedCode),

                () -> verify(observer, never()).onNext(any()),

                () -> verify(observer, never()).onCompleted()
        );
    }

    private CreateEventRequest createValidRequest() {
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

    private Event createEvent(long id) {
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
            Long userId,
            ParticipationStatus status,
            LocalDateTime signupTime) {

        Participates participation = new Participates();

        participation.setEventId(1L);
        participation.setUserId(userId);
        participation.setStatus(status);

        ReflectionTestUtils.setField(
                participation, "signupTime", signupTime);

        return participation;
    }
}