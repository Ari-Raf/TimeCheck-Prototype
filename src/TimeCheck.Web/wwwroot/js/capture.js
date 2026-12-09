// Edit and Cancel on a row of the Capture timesheet grid.
//
// Every editable cell holds two things: the hours as text (class "tc-view")
// and a number box (class "tc-edit"). The stylesheet shows one or the other
// depending on whether the row has the class "tc-editing". So all this file
// does is add or remove that class.

document.querySelectorAll('.tc-edit-button').forEach(function (button) {
    button.addEventListener('click', function () {
        var row = button.closest('tr');
        row.classList.add('tc-editing');

        var firstBox = row.querySelector('input.tc-hours-input');
        if (firstBox) {
            firstBox.focus();
            firstBox.select();
        }
    });
});

document.querySelectorAll('.tc-cancel-button').forEach(function (button) {
    button.addEventListener('click', function () {
        var row = button.closest('tr');

        // Put back the hours that were there when the page loaded.
        row.querySelectorAll('input.tc-hours-input').forEach(function (box) {
            box.value = box.defaultValue;
        });

        row.classList.remove('tc-editing');
    });
});
