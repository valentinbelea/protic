// ---------------------------------------------------------------------------
// Curriculum plans (Timetable › Curriculum plans, Administration › Global
// framework plans). Helpers of the dialogs loaded into #ptModal:
//  - dependent selects (profile of a track, specialization of a profile);
//  - the grades offered by the chosen cycle;
//  - the takeover wizard: a changed version or association is checked again
//    on the server (nothing is decided in the browser).
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var modal = document.getElementById('ptModal');
    if (!modal) return;

    // Options of a dependent select are shown only for the chosen parent (data-parent = data-id of the parent option).
    function filterChildren(form) {
        form.querySelectorAll('select[data-cu-parent]').forEach(function (child) {
            var parent = form.querySelector(child.getAttribute('data-cu-parent'));
            if (!parent) return;
            var chosen = parent.selectedOptions[0];
            var parentId = chosen && chosen.value ? chosen.getAttribute('data-id') : null;
            Array.prototype.forEach.call(child.options, function (o) {
                if (!o.value) return;
                var visible = !parentId || o.getAttribute('data-parent') === parentId;
                o.hidden = !visible;
                o.disabled = !visible;
                if (!visible && o.selected) child.value = '';
            });
        });
    }

    // Grades outside the cycle are hidden (and unchecked): the server checks them again.
    function filterGrades(form) {
        var cycle = form.querySelector('select[data-cu-cycle]');
        var box = form.querySelector('[data-cu-grades]');
        if (!cycle || !box) return;
        var o = cycle.selectedOptions[0];
        var from = o && o.value ? parseInt(o.getAttribute('data-from'), 10) : NaN;
        var to = o && o.value ? parseInt(o.getAttribute('data-to'), 10) : NaN;
        box.querySelectorAll('[data-grade]').forEach(function (label) {
            var g = parseInt(label.getAttribute('data-grade'), 10);
            var inside = isNaN(from) || isNaN(to) || (g >= from && g <= to);
            label.hidden = !inside;
            if (!inside) label.querySelector('input').checked = false;
        });
    }

    function init() {
        var form = modal.querySelector('form[data-cu-template]');
        if (!form) return;
        filterChildren(form);
        filterGrades(form);
    }

    modal.addEventListener('shown.bs.modal', init);
    new MutationObserver(init).observe(modal.querySelector('.modal-content'), { childList: true });

    modal.addEventListener('change', function (event) {
        var input = event.target;
        var template = input.closest('form[data-cu-template]');
        if (template) {
            if (input.matches('select[data-cu-cycle]')) {
                var boxes = template.querySelectorAll('[data-cu-grades] input');
                var anyChecked = Array.prototype.some.call(boxes, function (b) { return b.checked; });
                filterGrades(template);
                // A new cycle with nothing chosen: all its grades are proposed.
                if (!anyChecked) template.querySelectorAll('[data-cu-grades] [data-grade]:not([hidden]) input').forEach(function (b) { b.checked = true; });
            }
            if (input.matches('select')) filterChildren(template);
        }
        // Takeover: another version, or a changed association, is checked again by the server.
        if (input.matches('[data-cu-version]')) {
            var versionButton = modal.querySelector('[data-cu-version-button]');
            if (versionButton) versionButton.click();
        }
        if (input.matches('[data-cu-refresh]')) {
            var refresh = modal.querySelector('[data-cu-refresh-button]');
            if (refresh) refresh.click();
        }
    });
})();
