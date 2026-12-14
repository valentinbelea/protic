// ---------------------------------------------------------------------------
// School years and school calendar (Timetable › Configuration).
// - year selector: changes the selected year (GET ?year=), no current-year change;
// - year form: proposes the name from the dates, shows the week A date for A/B weeks;
// - calendar: click a day (details / add), drag over days (also across months) to
//   add a period for the interval; after a save the body is reloaded without a page reload;
// - period form: fields depending on the period type.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    // Year selector: submit on change.
    document.addEventListener('change', function (event) {
        var select = event.target.closest('[data-sc-yearpicker] select');
        if (select) select.form.submit();
    });

    // ---- Dialog forms (loaded later into #ptModal, so set up when they appear) ----
    function setupYearForm(form) {
        var start = form.querySelector('[data-sc-start]');
        var end = form.querySelector('[data-sc-end]');
        var name = form.querySelector('[data-sc-name]');
        var weekRef = form.querySelector('[data-sc-weekref]');
        var proposed = null;

        function propose() {
            if (!start.value || !end.value) return null;
            var a = start.value.substring(0, 4), b = end.value.substring(0, 4);
            return a === b ? a : a + '–' + b;
        }
        proposed = propose();
        function onDates() {
            var next = propose();
            // Only replace a name the user has not typed.
            if (next && (!name.value || name.value === proposed)) name.value = next;
            proposed = next;
        }
        start.addEventListener('change', onDates);
        end.addEventListener('change', onDates);

        function onWeekMode() {
            var ab = form.querySelector('[data-sc-weekmode]:checked');
            var on = ab && ab.value === 'AlternatingAB';
            weekRef.hidden = !on;
            weekRef.querySelector('input').required = on;
        }
        form.querySelectorAll('[data-sc-weekmode]').forEach(function (r) { r.addEventListener('change', onWeekMode); });
        onWeekMode();
    }

    function setupPeriodForm(form) {
        var type = form.querySelector('[data-sc-type]');
        var start = form.querySelector('[data-sc-start]');
        var end = form.querySelector('[data-sc-end]');
        var endWrap = form.querySelector('[data-sc-endwrap]');
        var recoveryWrap = form.querySelector('[data-sc-recoverywrap]');
        var classesWrap = form.querySelector('[data-sc-classeswrap]');
        var classes = form.querySelector('[data-sc-classes]');
        var name = form.querySelector('[data-sc-name]');
        var lastTypeName = null;

        function update(changed) {
            var option = type.options[type.selectedIndex];
            var recovery = option && option.dataset.recovery === 'true';
            var fixed = !option || !option.value || option.dataset.fixed === 'true';
            recoveryWrap.hidden = !recovery;
            recoveryWrap.querySelector('select').required = recovery;
            endWrap.hidden = recovery;
            if (recovery) end.value = start.value;
            classes.disabled = fixed;
            classesWrap.classList.toggle('opacity-75', fixed);
            if (option && option.value && (changed || fixed)) classes.checked = option.dataset.default === 'true';
            // Suggest the type as name while the user has not typed one.
            if (changed && option && option.value && (!name.value || name.value === lastTypeName)) {
                name.value = option.text;
                lastTypeName = option.text;
            }
        }
        type.addEventListener('change', function () { update(true); });
        start.addEventListener('change', function () {
            if (endWrap.hidden || !end.value || end.value < start.value) end.value = start.value;
        });
        // A disabled checkbox is not posted; the server derives the value from the type anyway.
        update(false);
    }

    var modalContent = document.querySelector('#ptModal .modal-content');
    if (modalContent) {
        new MutationObserver(function () {
            var yearForm = modalContent.querySelector('form[data-sc-yearform]');
            if (yearForm && !yearForm.dataset.ready) { yearForm.dataset.ready = '1'; setupYearForm(yearForm); }
            var periodForm = modalContent.querySelector('form[data-sc-periodform]');
            if (periodForm && !periodForm.dataset.ready) { periodForm.dataset.ready = '1'; setupPeriodForm(periodForm); }
        }).observe(modalContent, { childList: true, subtree: true });
    }

    // ---- Calendar ----
    var root = document.getElementById('sc-calendar');
    if (!root) return;
    var body = document.getElementById('sc-body');
    var live = document.getElementById('sc-live');
    var canEdit = root.dataset.canEdit === 'true';

    function withQuery(url, params) {
        var u = new URL(url, window.location.origin);
        Object.keys(params).forEach(function (k) { u.searchParams.set(k, params[k]); });
        return u.pathname + u.search;
    }

    function openDay(date, cell) {
        // Days without periods go straight to "add"; otherwise show the day (periods, edit, add).
        if (canEdit && cell && cell.dataset.periods === '0') {
            openCreate(date, date);
        } else {
            window.ptModal.open(withQuery(root.dataset.dayUrl, { date: date }), cell);
        }
    }

    function openCreate(start, end) {
        window.ptModal.open(withQuery(root.dataset.createUrl, { start: start, end: end }));
    }

    function refresh(message) {
        fetch(root.dataset.bodyUrl, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
            .then(function (r) { if (!r.ok) throw new Error(r.status); return r.text(); })
            .then(function (html) {
                body.innerHTML = html;
                if (message) announce(message);
            })
            .catch(function () { window.location.reload(); });
    }

    function announce(message) {
        live.textContent = message;
        var toast = document.createElement('div');
        toast.className = 'sc-toast';
        toast.setAttribute('aria-hidden', 'true');
        toast.textContent = message;
        document.body.appendChild(toast);
        setTimeout(function () { toast.classList.add('is-leaving'); }, 2200);
        setTimeout(function () { toast.remove(); }, 2700);
    }

    document.addEventListener('pt:calendar-changed', function (e) {
        refresh(e.detail && e.detail.message);
    });

    // Delete buttons of the period list: posted without leaving the page.
    body.addEventListener('submit', function (event) {
        var form = event.target.closest('form[data-sc-ajax]');
        if (!form) return;
        event.preventDefault();
        fetch(form.action, {
            method: 'POST', body: new FormData(form),
            headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin'
        })
            .then(function (r) { return r.json(); })
            .then(function (data) {
                if (data.error) { window.alert(data.error); return; }
                refresh(data.message);
            })
            .catch(function () { window.location.reload(); });
    });

    // Range selection with the mouse (or pen). Touch screens use taps and the forms.
    var anchor = null, current = null, dragging = false, pointerId = null, handledByPointer = false;

    function cellAt(x, y) {
        var el = document.elementFromPoint(x, y);
        return el ? el.closest('#sc-body .sc-day[data-date]') : null;
    }

    function paint() {
        var lo = anchor < current ? anchor : current;
        var hi = anchor < current ? current : anchor;
        body.querySelectorAll('.sc-day[data-date]').forEach(function (c) {
            var d = c.dataset.date;
            c.classList.toggle('is-selected', d >= lo && d <= hi);
        });
    }

    function clearSelection() {
        body.querySelectorAll('.sc-day.is-selected').forEach(function (c) { c.classList.remove('is-selected'); });
        anchor = current = null;
        dragging = false;
        root.classList.remove('is-selecting');
    }

    body.addEventListener('pointerdown', function (event) {
        if (!canEdit || event.button !== 0 || event.pointerType === 'touch') return;
        var cell = event.target.closest('.sc-day[data-date]');
        if (!cell) return;
        event.preventDefault(); // no text selection while dragging
        anchor = current = cell.dataset.date;
        dragging = true;
        handledByPointer = false;
        pointerId = event.pointerId;
        root.classList.add('is-selecting');
        paint();
    });

    document.addEventListener('pointermove', function (event) {
        if (!dragging || event.pointerId !== pointerId) return;
        var cell = cellAt(event.clientX, event.clientY);
        if (cell && cell.dataset.date !== current) {
            current = cell.dataset.date;
            paint();
        }
    });

    document.addEventListener('pointerup', function (event) {
        if (!dragging || event.pointerId !== pointerId) return;
        var lo = anchor < current ? anchor : current;
        var hi = anchor < current ? current : anchor;
        var single = lo === hi;
        var cell = body.querySelector('.sc-day[data-date="' + lo + '"]');
        dragging = false;
        handledByPointer = true;
        if (single) {
            clearSelection();
            openDay(lo, cell);
        } else {
            openCreate(lo, hi);
        }
    });

    document.addEventListener('keydown', function (event) {
        if (event.key === 'Escape' && dragging) clearSelection();
    });

    // Keyboard, touch and read-only users: a click (no drag) opens the day.
    body.addEventListener('click', function (event) {
        var cell = event.target.closest('.sc-day[data-date]');
        var handled = handledByPointer;
        handledByPointer = false;
        if (!cell || handled) return;
        openDay(cell.dataset.date, cell);
    });

    // The selection stays visible while its dialog is open.
    var modalEl = document.getElementById('ptModal');
    if (modalEl) modalEl.addEventListener('hidden.bs.modal', clearSelection);
})();
