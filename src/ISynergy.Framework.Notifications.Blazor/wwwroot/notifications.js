/**
 * Opens the pop-up as a modal dialog. The Escape key does not close it: the user answers with one of the buttons.
 * @param {HTMLDialogElement} dialog The dialog.
 */
export function open(dialog) {
  if (!dialog || dialog.open) {
    return;
  }

  dialog.addEventListener('cancel', event => event.preventDefault());
  // Chrome closes a dialog on the second Escape without asking, so the key itself is stopped as well.
  dialog.addEventListener('keydown', event => {
    if (event.key === 'Escape') {
      event.preventDefault();
    }
  });
  dialog.showModal();
}

/** Loads the newest version of the application, after a moment in which the answer is stored. */
export function reload() {
  setTimeout(() => location.reload(), 500);
}
