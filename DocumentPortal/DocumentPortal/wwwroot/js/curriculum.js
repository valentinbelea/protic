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

// ---------------------------------------------------------------------------
// Administration › Global framework plans › Synchronize the predefined plans.
// The dialog shows the dry analysis made by the server; the chosen plans are
// applied one per request (each in its own transaction), so the progress is
// real. Nothing is decided in the browser: each answer gives the result.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var modal = document.getElementById('ptModal');
    if (!modal) return;

    function format(text, args) {
        return (text || '').replace(/\{(\d+)\}/g, function (m, i) { return args[i] !== undefined ? args[i] : m; });
    }

    // Wide dialogs (data-pt-wide in the content).
    new MutationObserver(function () {
        var dialog = modal.querySelector('.modal-dialog');
        if (dialog) dialog.classList.toggle('modal-xl', !!modal.querySelector('[data-pt-wide]'));
    }).observe(modal.querySelector('.modal-content'), { childList: true });

    // The plans that can be applied, in the families shown (a family hidden by the filter is never applied).
    function boxes(scope) {
        return Array.prototype.slice.call(scope.querySelectorAll('input[name=codes]:not(:disabled)')).filter(function (b) {
            var group = b.closest('[data-cu-sync-group]');
            return !group || !group.hidden;
        });
    }

    function mark(box, list) {
        if (!box) return;
        var checked = list.filter(function (b) { return b.checked; }).length;
        box.checked = checked > 0 && checked === list.length;
        box.indeterminate = checked > 0 && checked < list.length;
    }

    function refreshSelection(root) {
        var list = boxes(root);
        mark(root.querySelector('[data-cu-sync-all]'), list);
        root.querySelectorAll('[data-cu-sync-group]').forEach(function (group) {
            mark(group.querySelector('[data-cu-sync-family-all]'), boxes(group));
        });
        var apply = modal.querySelector('[data-cu-sync-apply]');
        if (apply && !apply.dataset.done) apply.disabled = list.filter(function (b) { return b.checked; }).length === 0;
    }

    modal.addEventListener('change', function (event) {
        var root = event.target.closest('[data-cu-sync]');
        if (!root) return;
        if (event.target.matches('[data-cu-sync-all]')) boxes(root).forEach(function (b) { b.checked = event.target.checked; });
        if (event.target.matches('[data-cu-sync-family-all]'))
            boxes(event.target.closest('[data-cu-sync-group]')).forEach(function (b) { b.checked = event.target.checked; });
        if (event.target.matches('[data-cu-sync-family]')) {
            var wanted = event.target.value;
            root.querySelectorAll('[data-cu-sync-group]').forEach(function (group) {
                group.hidden = wanted !== '' && group.getAttribute('data-cu-sync-group') !== wanted;
            });
        }
        refreshSelection(root);
    });

    modal.addEventListener('click', function (event) {
        var button = event.target.closest('[data-cu-sync-apply]');
        if (!button) return;
        var root = modal.querySelector('[data-cu-sync]');
        if (!root) return;
        var codes = boxes(root).filter(function (b) { return b.checked; }).map(function (b) { return b.value; });
        if (codes.length === 0) return;

        var token = root.querySelector('input[name=__RequestVerificationToken]').value;
        var progress = root.querySelector('[data-cu-sync-progress]');
        var bar = progress.querySelector('.progress-bar');
        var text = root.querySelector('[data-cu-sync-progress-text]');
        var counts = { inserted: 0, version: 0, updated: 0, ignored: 0, subjects: 0, warnings: 0, error: 0 };
        button.disabled = true;
        root.querySelectorAll('input[type=checkbox]').forEach(function (b) { b.disabled = true; });
        root.querySelectorAll('select').forEach(function (b) { b.disabled = true; });
        progress.hidden = false;
        root.setAttribute('aria-busy', 'true');

        function step(i) {
            var pct = Math.round(i * 100 / codes.length);
            bar.style.width = pct + '%';
            progress.querySelector('[role=progressbar]').setAttribute('aria-valuenow', String(pct));
            if (i >= codes.length) return Promise.resolve();
            var row = root.querySelector('[data-cu-sync-row="' + codes[i] + '"]');
            var name = row ? row.querySelector('th .fw-semibold').textContent : codes[i];
            text.textContent = format(root.dataset.textProgress, [i + 1, codes.length, name]);
            var body = new URLSearchParams();
            body.append('code', codes[i]);
            body.append('__RequestVerificationToken', token);
            return fetch(root.dataset.url, {
                method: 'POST', body: body, credentials: 'same-origin',
                headers: { 'X-Requested-With': 'XMLHttpRequest', 'RequestVerificationToken': token }
            })
                .then(function (r) { return r.json().catch(function () { return { error: root.dataset.textFailed }; }); })
                .then(function (data) {
                    var status = row && row.querySelector('[data-cu-sync-status]');
                    var action = row && row.querySelector('[data-cu-sync-action]');
                    if (data.error) {
                        counts.error++;
                        if (action) action.textContent = data.error;
                        if (status) status.className = 'cu-seed cu-seed--error';
                        return;
                    }
                    counts[data.kind] = (counts[data.kind] || 0) + 1;
                    counts.subjects += data.addedSubjects || 0;
                    counts.warnings += (data.warnings || []).length;
                    if (status) {
                        status.textContent = data.status;
                        status.className = 'cu-seed ' + (data.applied ? 'cu-seed--done' : data.kind === 'error' ? 'cu-seed--error' : 'cu-seed--existing');
                    }
                    if (data.applied && row) row.querySelectorAll('.cu-sync__message').forEach(function (m) { m.remove(); });
                    if (action) {
                        action.textContent = '';
                        (data.messages || []).forEach(function (m) {
                            var line = document.createElement('span');
                            line.className = 'd-block';
                            line.textContent = m;
                            action.appendChild(line);
                        });
                        if (data.url) {
                            var link = document.createElement('a');
                            link.href = data.url;
                            link.className = 'd-block small';
                            link.textContent = button.dataset.openText || '↗';
                            action.appendChild(link);
                        }
                    }
                })
                .catch(function () { counts.error++; })
                .then(function () { return step(i + 1); });
        }

        step(0).then(function () {
            root.removeAttribute('aria-busy');
            bar.classList.remove('progress-bar-animated');
            text.textContent = root.dataset.textDone;
            var summary = root.querySelector('[data-cu-sync-summary]');
            Object.keys(counts).forEach(function (k) {
                var cell = summary.querySelector('[data-cu-count="' + k + '"]');
                if (cell) cell.textContent = String(counts[k]);
            });
            summary.hidden = false;
            summary.focus();
            button.hidden = true;
            // The list behind the dialog shows the new drafts.
            document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: {} }));
        });
    });
})();
