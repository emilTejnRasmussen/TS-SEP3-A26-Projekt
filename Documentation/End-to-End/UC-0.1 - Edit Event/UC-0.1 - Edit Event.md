Har fået ai til at omskrive usecase beskrivelsen til md for denne - har oprettet et fælles dokument for usecase beskrivelser i teams

## UC-0.1: Edit Event

| | Description |
|---|---|
| **Use Case** | UC-0.1: Edit Event |
| **Summary** | A host can edit an existing event to ensure participants have up-to-date information. |
| **User stories** | #80 |
| **Primary actor** | Event host |
| **Preconditions** | The user is authenticated. The user is a host of the event. The event has neither started nor been cancelled. |
| **Post conditions** | The event has been updated. Newly available places have been allocated to users on the waiting list, if applicable. Participants are notified of the changes. |
| **Includes** | None |

### Main scenario

1. The host selects "Edit event" on the event details page.
2. The system displays the edit form populated with the current event information.
3. The host modifies the event information. [ALT-0]
4. The host selects "Save changes".
5. The system verifies that the host is permitted to edit the event. [ALT-1]
6. The system validates the input. [ALT-2]
7. The system verifies that the maximum number of participants is not lower than the current number of registered participants. [ALT-3]
8. The system saves the updated event information. [ALT-4] [ALT-5]
9. The system initiates notifications to the participants.
10. The system displays the updated event details page.

### Alternative scenario

#### [ALT-0] Cancellation

1. The host selects "Cancel" before submitting the changes.
2. The system discards the unsaved changes.
3. The system returns to the event details page.

#### [ALT-1] Event can no longer be edited

1. The host is no longer authorized, the event has started, has been cancelled or no longer exists.
2. The system rejects the update.
3. The system displays a relevant error message.

#### [ALT-2] Invalid input

1. The host has entered invalid input data (see notes).
2. The system displays validation error messages.
3. The host can correct the input and try again.
4. The main scenario resumes at step 3.

#### [ALT-3] Insufficient capacity

1. The maximum number of participants is lower than the current number of registered participants.
2. The system displays an error message.
3. The host can adjust the capacity and try again.
4. The main scenario resumes at step 3.

#### [ALT-4] Increased capacity

1. The host has increased the maximum number of participants.
2. The system allocates available places to users on the waiting list in registration order.
3. The system saves the event and participation changes as one consistent operation. [ALT-5]
4. The main scenario resumes at step 9.

#### [ALT-5] Update fails

1. The system is unable to complete the update.
2. The system displays an error message.
3. The entered information is retained.
4. The host can attempt to save the changes again.
5. The main scenario resumes at step 3.

### Notes

- The same field validation rules apply as when creating an event.
- The event's date and time must be in the future.
- The event's identity, hosts and existing registered participants cannot be modified through this use case.
- Authorization, event state and participant capacity must be verified against the current state of the event when saving.
- Changes to event capacity and promotion of waiting-list users must be performed as one consistent operation.
- Event details, participation changes and their notifications commit in the same transaction. A failure creating notifications rolls back the complete update.
- Following #77, event-update notifications are created only when the title, location, date/time or maximum capacity changes. Unchanged saves and description-only changes do not create event-update notifications. Promoted users also receive a participation-status notification.
