export function show(dialog) {
    // Keep Blazor state in sync with Escape, and keep the modal open while submitting.
    dialog.addEventListener("cancel", event => {
        event.preventDefault();
        dialog.querySelector("[data-dialog-dismiss]").click();
    });
    dialog.showModal();
}

export function close(dialog) {
    dialog.close();
}
