// ---------------------------------------------------------------------------
// Timetable › Subjects: room compatibility matrix and the room check dialog.
// The matrix is rendered by the server; this script only edits the cells, keeps
// track of the changed rows and posts them (JSON) to SubjectCompatibility/Save.
// The compatibility rules themselves are applied on the server
// (RoomCompatibility); a refused row comes back with its message.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var root = document.querySelector('[data-pt-live]');
    var pop = document.getElementById('compat-pop');
    var icons = { 1: 'bi-exclamation-octagon-fill', 2: 'bi-star-fill', 3: 'bi-check-lg' };
    var css = { 1: 'mandatory', 2: 'preferred', 3: 'allowed' };
    var current = null;     // cell being edited
    var dirty = {};         // row key -> true
    var initialized = null; // matrix element the state belongs to

    function matrix() { return root && root.querySelector('[data-pt-compat]'); }
    function label(m, name) { return m.getAttribute('data-l-' + name) || ''; }
    function isDirty() { return Object.keys(dirty).length > 0; }

    // ---- cells -----------------------------------------------------------

    function readCell(td) {
        return { level: td.getAttribute('data-level') || '', eq: td.getAttribute('data-eq') === '1' };
    }

    function paint(td, state) {
        var m = matrix();
        td.setAttribute('data-level', state.level);
        td.setAttribute('data-eq', state.eq && state.level ? '1' : '0');
        var cell = td.querySelector('.pt-cell');
        var text = state.level
            ? label(m, css[state.level]) + (state.eq ? ' · ' + label(m, 'equipped') : '')
            : label(m, 'none');
        cell.className = 'pt-cell pt-cell--' + (state.level ? css[state.level] : 'none');
        cell.title = text;
        var mark = '';
        if (state.level) mark += '<i class="bi ' + icons[state.level] + '" aria-hidden="true"></i>';
        if (state.level && state.eq) mark += '<i class="bi bi-pc-display" aria-hidden="true"></i>';
        cell.innerHTML = '<span class="pt-cell__mark">' + mark + '</span><span class="visually-hidden"></span>';
        cell.querySelector('.visually-hidden').textContent = text;
    }

    function rowCells(tr) { return tr.querySelectorAll('td[data-col]'); }
    function generalRow(tr) { return tr.closest('tbody').querySelector('tr.pt-compat__general'); }

    // Inherited activity rows show the general rule.
    function mirrorInherited(tbody) {
        var general = tbody.querySelector('tr.pt-compat__general');
        tbody.querySelectorAll('tr.pt-compat__activity[data-inherited="true"]').forEach(function (tr) {
            rowCells(tr).forEach(function (td) {
                var source = general.querySelector('td[data-col="' + td.getAttribute('data-col') + '"]');
                paint(td, readCell(source));
            });
        });
    }

    function setInherited(tr, inherited) {
        tr.setAttribute('data-inherited', inherited ? 'true' : 'false');
        tr.classList.toggle('is-inherited', inherited);
        var badge = tr.querySelector('[data-compat-inherit-badge]');
        var revert = tr.querySelector('[data-compat-revert]');
        if (badge) badge.hidden = !inherited;
        if (revert) revert.hidden = inherited;
    }

    function markDirty(tr) {
        dirty[tr.getAttribute('data-row')] = true;
        tr.classList.add('is-dirty');
        tr.classList.remove('is-error');
        updateToolbar();
    }

    function updateToolbar() {
        var m = matrix();
        if (!m) return;
        var count = Object.keys(dirty).length;
        var box = m.querySelector('[data-compat-dirty]');
        if (box) {
            box.hidden = count === 0;
            m.querySelector('[data-compat-dirty-count]').textContent = count;
        }
        m.querySelectorAll('[data-compat-save], [data-compat-discard]').forEach(function (b) { b.disabled = count === 0; });
    }

    // ---- popover -----------------------------------------------------------

    function openPop(td) {
        if (!pop) return;
        current = td;
        var tr = td.closest('tr');
        var m = matrix();
        var head = m.querySelector('thead th[data-col="' + td.getAttribute('data-col') + '"]');
        var rowName = tr.querySelector('th').innerText.split('\n')[0].trim();
        pop.querySelector('#compat-pop-title').textContent = rowName + ' · ' + (head ? head.innerText.trim() : '');
        var state = readCell(td);
        pop.querySelectorAll('[data-level]').forEach(function (b) {
            b.setAttribute('aria-pressed', b.getAttribute('data-level') === state.level ? 'true' : 'false');
        });
        var eq = pop.querySelector('#compat-pop-eq');
        eq.checked = state.eq;
        eq.disabled = !state.level;
        pop.hidden = false;
        var rect = td.getBoundingClientRect();
        var left = Math.min(rect.left + window.scrollX, window.scrollX + document.documentElement.clientWidth - pop.offsetWidth - 8);
        pop.style.left = Math.max(8, left) + 'px';
        pop.style.top = (rect.bottom + window.scrollY + 4) + 'px';
        var focus = pop.querySelector('[aria-pressed="true"]') || pop.querySelector('[data-level]');
        focus.focus();
    }

    function closePop(returnFocus) {
        if (!pop || pop.hidden) return;
        pop.hidden = true;
        if (returnFocus && current) {
            var button = current.querySelector('button.pt-cell');
            if (button) button.focus();
        }
        current = null;
    }

    function apply(state) {
        if (!current) return;
        var tr = current.closest('tr');
        // Editing an inherited activity: it gets its own rules, starting from the general ones.
        if (tr.getAttribute('data-inherited') === 'true') setInherited(tr, false);
        paint(current, state);
        markDirty(tr);
        if (tr.classList.contains('pt-compat__general')) mirrorInherited(tr.closest('tbody'));
    }

    if (pop) {
        pop.addEventListener('click', function (event) {
            var button = event.target.closest('[data-level]');
            if (!button || !current) return;
            var level = button.getAttribute('data-level');
            var eq = pop.querySelector('#compat-pop-eq').checked;
            apply({ level: level, eq: level ? eq : false });
            closePop(true);
        });
        pop.querySelector('#compat-pop-eq').addEventListener('change', function (event) {
            if (!current) return;
            var state = readCell(current);
            if (!state.level) return;
            apply({ level: state.level, eq: event.target.checked });
        });
        pop.addEventListener('keydown', function (event) {
            if (event.key === 'Escape') { event.preventDefault(); closePop(true); }
        });
        document.addEventListener('mousedown', function (event) {
            if (!pop.hidden && !pop.contains(event.target) && !event.target.closest('td[data-col]')) closePop(false);
        });
        window.addEventListener('resize', function () { closePop(false); });
    }

    // ---- filters, expand/collapse, highlight -------------------------------

    function applyFilters(pushUrl) {
        var m = matrix();
        if (!m) return;
        var term = (m.querySelector('[data-compat-subject]').value || '').trim().toLowerCase();
        var roomType = m.querySelector('[data-compat-roomtype]').value;
        m.querySelectorAll('tbody[data-subject]').forEach(function (tbody) {
            tbody.hidden = term !== '' && tbody.getAttribute('data-search').indexOf(term) === -1;
        });
        m.querySelectorAll('[data-col]').forEach(function (cell) {
            cell.hidden = roomType !== '' && cell.getAttribute('data-col') !== roomType;
        });
        if (pushUrl) {
            var url = new URL(window.location.href);
            if (term) url.searchParams.set('subject', term); else url.searchParams.delete('subject');
            if (roomType) url.searchParams.set('roomType', roomType); else url.searchParams.delete('roomType');
            history.replaceState(null, '', url.toString());
            root.dataset.src = root.dataset.src.split('?')[0] + url.search;
        }
    }

    function toggle(tbody, open) {
        tbody.querySelectorAll('tr.pt-compat__activity').forEach(function (tr) { tr.hidden = !open; });
        var button = tbody.querySelector('[data-compat-toggle]');
        if (button) button.setAttribute('aria-expanded', open ? 'true' : 'false');
        tbody.classList.toggle('is-collapsed', !open);
    }

    function highlight(td, on) {
        var m = matrix();
        var col = td.getAttribute('data-col');
        td.closest('tr').classList.toggle('is-hover', on);
        m.querySelectorAll('[data-col="' + col + '"]').forEach(function (cell) { cell.classList.toggle('is-hover', on); });
    }

    // ---- save ----------------------------------------------------------------

    function collect() {
        var m = matrix();
        var columns = Array.prototype.map.call(m.querySelectorAll('thead th[data-col]'), function (th) { return parseInt(th.getAttribute('data-col'), 10); });
        return Object.keys(dirty).map(function (key) {
            var tr = m.querySelector('tr[data-row="' + key + '"]');
            var activity = tr.getAttribute('data-activity');
            var row = {
                subjectId: parseInt(tr.closest('tbody').getAttribute('data-subject'), 10),
                activityTypeId: activity ? parseInt(activity, 10) : null,
                inherit: tr.getAttribute('data-inherited') === 'true',
                roomTypeIds: columns,
                rules: []
            };
            if (!row.inherit) {
                rowCells(tr).forEach(function (td) {
                    var state = readCell(td);
                    if (state.level) row.rules.push({ roomTypeId: parseInt(td.getAttribute('data-col'), 10), level: parseInt(state.level, 10), requiresEquippedSeat: state.eq });
                });
            }
            return row;
        });
    }

    function save() {
        var m = matrix();
        var button = m.querySelector('[data-compat-save]');
        var errors = m.querySelector('[data-compat-errors]');
        button.disabled = true;
        errors.hidden = true;
        fetch(m.getAttribute('data-save'), {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/json',
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': m.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify({ rows: collect() })
        })
            .then(function (r) {
                var type = r.headers.get('Content-Type') || '';
                if (type.indexOf('application/json') === -1) throw new Error(r.status);
                return r.json();
            })
            .then(function (data) {
                if (data.error) {
                    showErrors(data);
                    button.disabled = false;
                    return;
                }
                dirty = {};
                document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: data.message } }));
            })
            .catch(function () {
                button.disabled = false;
                errors.textContent = label(m, 'saved-error');
                errors.hidden = false;
            });
    }

    function showErrors(data) {
        var m = matrix();
        var errors = m.querySelector('[data-compat-errors]');
        errors.innerHTML = '';
        var title = document.createElement('div');
        title.textContent = data.error;
        errors.appendChild(title);
        var list = document.createElement('ul');
        list.className = 'mb-0';
        Object.keys(data.rows || {}).forEach(function (key) {
            var tr = m.querySelector('tr[data-row="' + key + '"]');
            if (!tr) return;
            tr.classList.add('is-error');
            var th = tr.querySelector('th');
            var subject = tr.closest('tbody').querySelector('tr.pt-compat__general th').innerText.split('\n')[0].trim();
            var name = tr.classList.contains('pt-compat__general') ? subject : subject + ' · ' + th.innerText.split('\n')[0].trim();
            var item = document.createElement('li');
            item.textContent = name + ': ' + data.rows[key];
            list.appendChild(item);
            toggle(tr.closest('tbody'), true);
        });
        errors.appendChild(list);
        errors.hidden = false;
        errors.scrollIntoView({ block: 'nearest' });
    }

    // ---- wiring ----------------------------------------------------------------

    function init() {
        var m = matrix();
        if (!m || m === initialized) return;
        initialized = m;
        dirty = {};
        closePop(false);
        var params = new URL(window.location.href).searchParams;
        if (params.get('subject')) m.querySelector('[data-compat-subject]').value = params.get('subject');
        if (params.get('roomType')) m.querySelector('[data-compat-roomtype]').value = params.get('roomType');
        applyFilters(false);
        updateToolbar();
    }

    if (root) {
        new MutationObserver(init).observe(root, { childList: true });
        init();

        root.addEventListener('click', function (event) {
            var m = matrix();
            if (!m) return;
            var cell = event.target.closest('button.pt-cell');
            if (cell && m.getAttribute('data-can-edit') === 'true') {
                var td = cell.closest('td');
                if (current === td && !pop.hidden) closePop(false); else openPop(td);
                return;
            }
            var toggleButton = event.target.closest('[data-compat-toggle]');
            if (toggleButton) {
                toggle(toggleButton.closest('tbody'), toggleButton.getAttribute('aria-expanded') !== 'true');
                return;
            }
            var expand = event.target.closest('[data-compat-expand]');
            if (expand) {
                var open = expand.getAttribute('data-compat-expand') === 'true';
                m.querySelectorAll('tbody[data-subject]').forEach(function (tbody) { toggle(tbody, open); });
                return;
            }
            var revert = event.target.closest('[data-compat-revert]');
            if (revert) {
                var tr = revert.closest('tr');
                setInherited(tr, true);
                mirrorInherited(tr.closest('tbody'));
                markDirty(tr);
                return;
            }
            if (event.target.closest('[data-compat-save]')) { save(); return; }
            if (event.target.closest('[data-compat-discard]')) {
                dirty = {};
                document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: {} }));
            }
        });

        root.addEventListener('input', function (event) {
            if (event.target.matches('[data-compat-subject], [data-compat-roomtype]')) applyFilters(true);
        });

        root.addEventListener('mouseover', function (event) {
            var td = event.target.closest('td[data-col]');
            if (td && matrix()) highlight(td, true);
        });
        root.addEventListener('mouseout', function (event) {
            var td = event.target.closest('td[data-col]');
            if (td && matrix()) highlight(td, false);
        });

        // Leaving with unsaved changes: tabs, links of the page, reload.
        document.addEventListener('click', function (event) {
            if (!isDirty()) return;
            var link = event.target.closest('[data-pt-live-tab], [data-pt-live-reset], a[href]:not([href^="#"])');
            if (!link || (pop && pop.contains(link))) return;
            var m = matrix();
            if (!m || !window.confirm(label(m, 'leave'))) {
                event.preventDefault();
                event.stopImmediatePropagation();
                return;
            }
            dirty = {};
        }, true);
        window.addEventListener('beforeunload', function (event) {
            if (!isDirty()) return;
            event.preventDefault();
            event.returnValue = '';
        });
    }

    // ---- room check dialog: activities of the chosen subject ---------------------

    function syncActivities(form) {
        var subject = form.querySelector('select[name="Input.SubjectId"]');
        var activity = form.querySelector('select[name="Input.ActivityTypeId"]');
        if (!subject || !activity) return;
        Array.prototype.forEach.call(activity.options, function (option) {
            var owner = option.getAttribute('data-subject');
            var visible = !owner || owner === subject.value;
            option.hidden = !visible;
            option.disabled = !visible;
            if (!visible && option.selected) activity.value = '';
        });
    }

    var modal = document.getElementById('ptModal');
    if (modal) {
        modal.addEventListener('change', function (event) {
            var form = event.target.closest('form[data-pt-roomcheck]');
            if (form && event.target.name === 'Input.SubjectId') syncActivities(form);
        });
        new MutationObserver(function () {
            var form = modal.querySelector('form[data-pt-roomcheck]');
            if (form) syncActivities(form);
            // Wide dialogs (catalog preview, room check results).
            modal.querySelector('.modal-dialog').classList.toggle('modal-xl', !!modal.querySelector('[data-pt-wide]'));
        }).observe(modal.querySelector('.modal-content'), { childList: true });
    }
})();
