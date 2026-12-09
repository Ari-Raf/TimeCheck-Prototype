// Plain JavaScript shared by every page.

// Slow buttons: a form with class "tc-loading-form" disables its button and
// shows its "tc-loading-note" once it is submitted, so a click that takes a
// few seconds (Load sample week) is not clicked twice.
document.querySelectorAll('.tc-loading-form').forEach(function (form) {
    form.addEventListener('submit', function () {
        var note = form.querySelector('.tc-loading-note');
        if (note) {
            note.hidden = false;
        }

        // Disable on the next tick. Disabling straight away would stop the
        // browser from sending the form at all.
        setTimeout(function () {
            form.querySelectorAll('button').forEach(function (button) {
                button.disabled = true;
            });
        }, 0);
    });
});
