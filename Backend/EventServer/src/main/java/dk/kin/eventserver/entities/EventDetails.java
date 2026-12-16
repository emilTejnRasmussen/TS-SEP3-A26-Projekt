package dk.kin.eventserver.entities;

import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;

import java.time.LocalDateTime;

public record EventDetails(
        @NotBlank
        String title,

        @NotBlank
        String shortDescription,

        String longDescription,

        @NotBlank
        String location,

        @Positive
        int maxParticipants,

        @NotNull
        LocalDateTime dateTime
)
{
}