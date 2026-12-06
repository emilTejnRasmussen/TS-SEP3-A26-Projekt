package dk.kin.eventserver.unit.grpc;

import dk.kin.eventserver.exceptions.ResourceNotFoundException;
import dk.kin.eventserver.services.ParticipationService;
import io.grpc.Status;
import io.grpc.StatusRuntimeException;
import io.grpc.stub.StreamObserver;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.extension.ExtendWith;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.EnumSource;
import org.junit.jupiter.params.provider.MethodSource;
import org.junit.jupiter.params.provider.Arguments;
import org.mockito.ArgumentCaptor;
import org.mockito.InOrder;
import org.mockito.InjectMocks;
import org.mockito.Mock;
import org.mockito.junit.jupiter.MockitoExtension;

import java.util.stream.Stream;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.Mockito.*;

import dk.kin.eventserver.grpc.CancelParticipationRequest;
import dk.kin.eventserver.grpc.JoinEventRequest;
import dk.kin.eventserver.grpc.ParticipationGrpcService;
import dk.kin.eventserver.grpc.ParticipationResponse;
import dk.kin.eventserver.grpc.ParticipationStatus;

@ExtendWith(MockitoExtension.class)
class ParticipationGrpcServiceTest {

    private static final long EVENT_ID = 1L;
    private static final long USER_ID = 2L;
    private static final int WAITING_LIST_POSITION = 3;

    @Mock
    private ParticipationService participationService;

    @Mock
    private StreamObserver<ParticipationResponse> responseObserver;

    @InjectMocks
    private ParticipationGrpcService participationGrpcService;

    private JoinEventRequest joinRequest;
    private CancelParticipationRequest cancelRequest;

    @BeforeEach
    void setUp() {
        joinRequest = JoinEventRequest.newBuilder()
                .setEventId(EVENT_ID)
                .setUserId(USER_ID)
                .build();

        cancelRequest = CancelParticipationRequest.newBuilder()
                .setEventId(EVENT_ID)
                .setUserId(USER_ID)
                .build();
    }

    // --------------------------------------------------
    // joinEvent
    // --------------------------------------------------

    @ParameterizedTest
    @EnumSource(dk.kin.eventserver.entities.ParticipationStatus.class)
    void joinEvent_shouldReturnCorrectGrpcStatus(
            dk.kin.eventserver.entities.ParticipationStatus serviceStatus) {

        when(participationService.joinEvent(EVENT_ID, USER_ID))
                .thenReturn(serviceStatus);

        if (serviceStatus ==
                dk.kin.eventserver.entities.ParticipationStatus.WAITING_LIST) {
            when(participationService.getPlaceOnWaitingList(EVENT_ID, USER_ID))
                    .thenReturn(WAITING_LIST_POSITION);
        }

        participationGrpcService.joinEvent(joinRequest, responseObserver);

        ArgumentCaptor<ParticipationResponse> responseCaptor =
                ArgumentCaptor.forClass(ParticipationResponse.class);

        InOrder inOrder = inOrder(responseObserver);
        inOrder.verify(responseObserver).onNext(responseCaptor.capture());
        inOrder.verify(responseObserver).onCompleted();

        ParticipationResponse response = responseCaptor.getValue();

        assertThat(response.getEventId()).isEqualTo(EVENT_ID);
        assertThat(response.getUserId()).isEqualTo(USER_ID);
        assertThat(response.getStatus())
                .isEqualTo(toExpectedGrpcStatus(serviceStatus));

        if (serviceStatus ==
                dk.kin.eventserver.entities.ParticipationStatus.WAITING_LIST) {

            assertThat(response.getPlaceOnWaitingList())
                    .isEqualTo(WAITING_LIST_POSITION);

            verify(participationService)
                    .getPlaceOnWaitingList(EVENT_ID, USER_ID);

        } else {
            assertThat(response.getPlaceOnWaitingList()).isZero();

            verify(participationService, never())
                    .getPlaceOnWaitingList(anyLong(), anyLong());
        }

        verify(participationService).joinEvent(EVENT_ID, USER_ID);
        verifyNoMoreInteractions(responseObserver);
    }

    @Test
    void joinEvent_shouldReturnErrorWhenWaitingListPositionCannotBeRetrieved() {

        when(participationService.joinEvent(EVENT_ID, USER_ID))
                .thenReturn(
                        dk.kin.eventserver.entities.ParticipationStatus.WAITING_LIST
                );

        when(participationService.getPlaceOnWaitingList(EVENT_ID, USER_ID))
                .thenThrow(new IllegalStateException(
                        "User was not found on waiting list"
                ));

        participationGrpcService.joinEvent(joinRequest, responseObserver);

        verifyError(
                Status.Code.FAILED_PRECONDITION,
                "User was not found on waiting list"
        );
    }

    // --------------------------------------------------
    // cancelParticipation
    // --------------------------------------------------

    @Test
    void cancelParticipation_shouldReturnCancelledStatus() {

        participationGrpcService.cancelParticipation(
                cancelRequest,
                responseObserver
        );

        ArgumentCaptor<ParticipationResponse> responseCaptor =
                ArgumentCaptor.forClass(ParticipationResponse.class);

        InOrder inOrder = inOrder(responseObserver);
        inOrder.verify(responseObserver).onNext(responseCaptor.capture());
        inOrder.verify(responseObserver).onCompleted();

        ParticipationResponse response = responseCaptor.getValue();

        assertThat(response.getEventId()).isEqualTo(EVENT_ID);
        assertThat(response.getUserId()).isEqualTo(USER_ID);
        assertThat(response.getStatus())
                .isEqualTo(ParticipationStatus.CANCELLED);

        verify(participationService)
                .cancelParticipation(EVENT_ID, USER_ID);

        verifyNoMoreInteractions(responseObserver);
    }

    @Test
    void cancelParticipation_shouldReturnNotFoundWhenEventDoesNotExist() {

        doThrow(new ResourceNotFoundException("Event not found"))
                .when(participationService)
                .cancelParticipation(EVENT_ID, USER_ID);

        participationGrpcService.cancelParticipation(
                cancelRequest,
                responseObserver
        );

        verifyError(Status.Code.NOT_FOUND, "Event not found");
    }

    // --------------------------------------------------
    // Exception handling
    // --------------------------------------------------

    @ParameterizedTest
    @MethodSource("exceptionMappings")
    void joinEvent_shouldMapExceptionsToCorrectGrpcStatus(
            Exception exception,
            Status.Code expectedCode,
            String expectedDescription) {

        when(participationService.joinEvent(EVENT_ID, USER_ID))
                .thenThrow(exception);

        participationGrpcService.joinEvent(joinRequest, responseObserver);

        verifyError(expectedCode, expectedDescription);
    }

    private static Stream<Arguments> exceptionMappings() {
        return Stream.of(
                Arguments.of(
                        new ResourceNotFoundException("Event not found"),
                        Status.Code.NOT_FOUND,
                        "Event not found"
                ),
                Arguments.of(
                        new IllegalArgumentException("Hosts cannot participate"),
                        Status.Code.FAILED_PRECONDITION,
                        "Hosts cannot participate"
                ),
                Arguments.of(
                        new IllegalStateException("Event has already started"),
                        Status.Code.FAILED_PRECONDITION,
                        "Event has already started"
                ),
                Arguments.of(
                        new RuntimeException("Unexpected database error"),
                        Status.Code.INTERNAL,
                        "An unexpected error occurred"
                )
        );
    }

    // --------------------------------------------------
    // Helpers
    // --------------------------------------------------

    private void verifyError(
            Status.Code expectedCode,
            String expectedDescription) {

        ArgumentCaptor<Throwable> errorCaptor =
                ArgumentCaptor.forClass(Throwable.class);

        verify(responseObserver).onError(errorCaptor.capture());

        Status status = Status.fromThrowable(errorCaptor.getValue());

        assertThat(status.getCode()).isEqualTo(expectedCode);
        assertThat(status.getDescription()).isEqualTo(expectedDescription);

        verify(responseObserver, never()).onNext(any());
        verify(responseObserver, never()).onCompleted();
    }

    private ParticipationStatus toExpectedGrpcStatus(
            dk.kin.eventserver.entities.ParticipationStatus status) {

        return switch (status) {
            case SIGNED_UP -> ParticipationStatus.SIGNED_UP;
            case WAITING_LIST -> ParticipationStatus.WAITING_LIST;
            case CANCELLED -> ParticipationStatus.CANCELLED;
            case SHOWED_UP -> ParticipationStatus.SHOWED_UP;
            case NO_SHOW -> ParticipationStatus.NO_SHOW;
        };
    }
}