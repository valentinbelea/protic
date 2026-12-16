// ---------------------------------------------------------------------------
// Timetable › Classes and groups. The tab content is refreshed by
// infrastructure.js ([data-pt-live]); this file adds the interactive parts:
//  - the class dialog (cascading selects, generated name, shift timeline,
//    room seats, form teacher warning);
//  - "Generate classes" (classes to add per level, bulk values, totals);
//  - the groups bar (drag of the separators, numeric editing);
//  - the room board (drag and drop, fit colors).
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var root = document.querySelector('[data-pt-live]');
    var modal = document.getElementById('ptModal');

    function token() {
        var input = document.querySelector('input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function postJson(url, body) {
        return fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'XMLHttpRequest', 'RequestVerificationToken': token() },
            body: JSON.stringify(body)
        }).then(function (r) {
            var type = r.headers.get('Content-Type') || '';
            if (type.indexOf('application/json') === -1) throw new Error(r.status);
            return r.json();
        });
    }

    function changed(message) {
        document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: message } }));
    }

    function showError(message) {
        var content = modal && modal.querySelector('.modal-content');
        if (!content) { window.alert(message); return; }
        content.innerHTML = '<div class="modal-header"><h2 class="modal-title h5"></h2><button type="button" class="btn-close" data-bs-dismiss="modal"></button></div>' +
            '<div class="modal-body"><div class="alert alert-danger mb-0" role="alert"></div></div>';
        content.querySelector('.modal-title').textContent = (root && root.dataset.errorTitle) || '';
        content.querySelector('.alert').textContent = message;
        bootstrap.Modal.getOrCreateInstance(modal).show();
    }

    function format(text) {
        var args = Array.prototype.slice.call(arguments, 1);
        return String(text || '').replace(/\{(\d+)\}/g, function (m, i) { return args[+i] !== undefined ? args[+i] : m; });
    }

    // Spreadsheet-like suffixes (the same as ClassSuffixes on the server).
    function suffixAt(index) {
        var s = '', n = index + 1;
        while (n > 0) { n--; s = String.fromCharCode(65 + n % 26) + s; n = Math.floor(n / 26); }
        return s;
    }
    function missingSuffixes(existing, total) {
        var used = {}, result = [];
        existing.forEach(function (e) { if (e) used[e.toUpperCase()] = true; });
        var toAdd = total - existing.filter(Boolean).length;
        for (var i = 0; result.length < toAdd && i < 2000; i++) { var s = suffixAt(i); if (!used[s]) result.push(s); }
        return result;
    }

    // ---- Class dialog -------------------------------------------------------

    function filterOptions(select, keep) {
        if (!select) return;
        Array.prototype.forEach.call(select.options, function (o) {
            if (!o.value) return;
            var show = keep(o);
            o.hidden = !show;
            o.disabled = !show;
        });
        var current = select.options[select.selectedIndex];
        if (current && current.value && current.disabled) select.value = '';
    }

    function initClassForm(form) {
        var q = function (sel) { return form.querySelector(sel); };
        var cycle = q('[data-cl-cycle]'), level = q('[data-cl-level]'), suffix = q('[data-cl-suffix]'), name = q('[data-cl-name]');
        var track = q('[data-cl-track]'), profile = q('[data-cl-profile]'), spec = q('[data-cl-spec]'), regime = q('[data-cl-regime]');
        var shift = q('[data-cl-shift]'), room = q('[data-cl-room]'), students = q('[data-cl-students]'), teacher = q('[data-cl-teacher]');

        function levelOption() { return level.options[level.selectedIndex]; }
        function cycleId() {
            var o = levelOption();
            return (o && o.value && o.getAttribute('data-cycle')) || cycle.value;
        }

        function updateName() {
            var o = levelOption();
            var s = (suffix.value || '').trim().toUpperCase();
            name.textContent = o && o.value ? (o.getAttribute('data-short') + ' ' + s).trim() : '—';
        }

        function updateStructure() {
            var c = cycleId();
            var cycleOption = Array.prototype.find.call(cycle.options, function (o) { return o.value === c; });
            q('[data-cl-nospecs]').hidden = !(cycleOption && cycleOption.getAttribute('data-specs') === '0');
            filterOptions(track, function (o) { return !c || (',' + o.getAttribute('data-cycles') + ',').indexOf(',' + c + ',') >= 0; });
            filterOptions(profile, function (o) { return !track.value || o.getAttribute('data-track') === track.value; });
            filterOptions(spec, function (o) {
                var trackOk = track.value ? o.getAttribute('data-track') === track.value
                    : !c || Array.prototype.some.call(track.options, function (t) { return t.value === o.getAttribute('data-track') && !t.disabled; });
                return trackOk && (!profile.value || o.getAttribute('data-profile') === profile.value);
            });
        }

        function updateRegime() {
            var o = regime.options[regime.selectedIndex];
            var kind = o && o.value ? o.getAttribute('data-kind') : '';
            form.querySelectorAll('[data-cl-when]').forEach(function (el) { el.hidden = el.getAttribute('data-cl-when') !== kind; });
        }

        function updateShift() {
            var o = levelOption();
            var inherit = shift.querySelector('[data-cl-inherit]');
            var def = o && o.value ? o.getAttribute('data-default-shift') : '';
            var defName = o && o.value ? o.getAttribute('data-default-name') : '';
            inherit.textContent = inherit.textContent.replace(/ \(.*\)$/, '') + (defName ? ' (' + defName + ')' : (o && o.value ? ' (—)' : ''));
            var id = shift.value || def;
            form.querySelectorAll('[data-cl-mini]').forEach(function (el) { el.hidden = el.getAttribute('data-cl-mini') !== id; });
            q('[data-cl-shift-note]').hidden = !!shift.value;
        }

        function updateRoom() {
            var info = q('[data-cl-roominfo]');
            var o = room.options[room.selectedIndex];
            if (!o || !o.value) { info.textContent = ''; info.className = 'cl-form__roominfo small'; return; }
            var cap = +o.getAttribute('data-capacity'), n = +students.value || 0;
            var parts = [o.getAttribute('data-type')];
            if (o.getAttribute('data-building')) parts.push(o.getAttribute('data-building'));
            if (o.getAttribute('data-floor')) parts.push(info.getAttribute('data-text-floor') + ' ' + o.getAttribute('data-floor'));
            parts.push(cap >= n ? format(info.getAttribute('data-text-free'), cap - n) : format(info.getAttribute('data-text-short'), n - cap));
            info.textContent = parts.join(' · ');
            info.className = 'cl-form__roominfo small ' + (cap >= n ? 'text-success' : 'text-danger');
        }

        function updateTeacher() {
            var warn = q('[data-cl-teacher-warn]');
            var o = teacher.options[teacher.selectedIndex];
            var classes = o && o.value ? o.getAttribute('data-classes') : '';
            warn.hidden = !classes;
            if (classes) warn.textContent = format(warn.getAttribute('data-text'), classes);
        }

        cycle.addEventListener('change', function () {
            filterOptions(level, function (o) { return !cycle.value || o.getAttribute('data-cycle') === cycle.value; });
            updateName(); updateStructure(); updateShift();
        });
        level.addEventListener('change', function () {
            var o = levelOption();
            if (o && o.value) cycle.value = o.getAttribute('data-cycle');
            var url = form.getAttribute('data-suggest');
            if (url && o && o.value) {
                fetch(url + '&level=' + o.value, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
                    .then(function (r) { return r.json(); })
                    .then(function (d) { if (d.suffix) { suffix.value = d.suffix; updateName(); } })
                    .catch(function () { });
            }
            updateName(); updateStructure(); updateShift();
        });
        suffix.addEventListener('input', updateName);
        track.addEventListener('change', function () { profile.value = ''; updateStructure(); });
        profile.addEventListener('change', updateStructure);
        spec.addEventListener('change', function () {
            var o = spec.options[spec.selectedIndex];
            if (o && o.value) {
                track.value = o.getAttribute('data-track');
                profile.value = o.getAttribute('data-profile');
            }
            updateStructure();
        });
        regime.addEventListener('change', updateRegime);
        shift.addEventListener('change', updateShift);
        room.addEventListener('change', updateRoom);
        students.addEventListener('input', updateRoom);
        teacher.addEventListener('change', updateTeacher);
        form.querySelectorAll('[data-cl-tab]').forEach(function (b) {
            b.addEventListener('shown.bs.tab', function () { q('[data-cl-section]').value = b.getAttribute('data-cl-tab'); });
        });

        if (cycle.value) filterOptions(level, function (o) { return o.getAttribute('data-cycle') === cycle.value || o.selected; });
        updateName(); updateStructure(); updateRegime(); updateShift(); updateRoom(); updateTeacher();
    }

    // ---- Generate classes ---------------------------------------------------

    function initGenerate(form) {
        function levelRow(row) {
            var existing = (row.getAttribute('data-existing') || '').split(',').filter(Boolean);
            var desired = +row.querySelector('[data-cl-desired]').value || 0;
            var adds = missingSuffixes(existing, desired);
            var out = row.querySelector('[data-cl-adds]');
            out.textContent = adds.length ? '+ ' + adds.map(function (s) { return row.getAttribute('data-short') + ' ' + s; }).join(', ') : '';
        }
        form.querySelectorAll('[data-cl-levelrow]').forEach(levelRow);

        function footer() {
            var foot = form.querySelector('[data-cl-genfoot]');
            if (!foot) return;
            var count = 0, students = +foot.getAttribute('data-existing-students') || 0, perShift = {};
            form.querySelectorAll('[data-cl-genrow]').forEach(function (row) {
                if (!row.querySelector('[data-cl-rowselect]').checked) return;
                count++;
                students += +row.querySelector('[data-cl-students]').value || 0;
                var sel = row.querySelector('[data-cl-rowshift]');
                var label = sel.options[sel.selectedIndex] ? sel.options[sel.selectedIndex].text : '?';
                perShift[label] = (perShift[label] || 0) + 1;
            });
            foot.querySelector('[data-foot="count"]').textContent = count;
            foot.querySelector('[data-foot="students"]').textContent = students;
            var shifts = foot.querySelector('[data-foot="shifts"]');
            shifts.textContent = '';
            Object.keys(perShift).forEach(function (k) {
                var b = document.createElement('span');
                b.className = 'pt-typebadge';
                b.innerHTML = '<b></b> ';
                b.querySelector('b').textContent = perShift[k];
                b.appendChild(document.createTextNode(k));
                shifts.appendChild(b);
                shifts.appendChild(document.createTextNode(' '));
            });
            var save = form.querySelector('[data-cl-gensave]');
            if (save) save.disabled = count === 0;
        }

        form.addEventListener('input', function (event) {
            var t = event.target;
            var row = t.closest('[data-cl-levelrow]');
            if (row && t.matches('[data-cl-desired]')) {
                levelRow(row);
                row.querySelector('[data-cl-levelcheck]').checked = true;
            }
            if (t.closest('[data-cl-genrow]')) footer();
        });
        form.addEventListener('change', function (event) {
            var t = event.target;
            var all = t.getAttribute('data-cl-checkall');
            if (all === 'levels') form.querySelectorAll('[data-cl-levelcheck]').forEach(function (c) { c.checked = t.checked; });
            if (all === 'mark') form.querySelectorAll('[data-cl-mark]').forEach(function (c) { c.checked = t.checked; });
            if (t.closest('[data-cl-genrow]')) footer();
        });
        form.addEventListener('click', function (event) {
            if (!event.target.closest('[data-cl-bulk-apply]')) return;
            var bulk = form.querySelector('[data-cl-bulk]');
            var marked = Array.prototype.filter.call(form.querySelectorAll('[data-cl-genrow]'), function (r) { return r.querySelector('[data-cl-mark]').checked; });
            bulk.querySelectorAll('[data-bulk]').forEach(function (field) {
                if (field.value === '') return;
                marked.forEach(function (row) {
                    var target = row.querySelector('[data-bulk-target="' + field.getAttribute('data-bulk') + '"]');
                    if (target) target.value = field.value;
                });
            });
            footer();
        });
        footer();
    }

    // ---- Promotion: a different source year or other options reload the preview.

    function initPromote(form) {
        form.addEventListener('change', function (event) {
            var kind = event.target.getAttribute('data-cl-autosubmit');
            if (event.target.getAttribute('data-cl-checkall') === 'promote') {
                form.querySelectorAll('[data-cl-promocheck]').forEach(function (c) { c.checked = event.target.checked; });
            }
            if (!kind) return;
            var button = document.createElement('button');
            button.type = 'submit';
            button.name = 'Input.Step';
            button.value = kind === 'source' ? 'source' : 'preview';
            button.hidden = true;
            form.appendChild(button);
            button.click();
        });
    }

    // ---- Generate groups: placed students --------------------------------------

    function initGenerateGroups(form) {
        var table = form.querySelector('[data-cl-ggrows]');
        if (!table) return;
        var out = form.querySelector('[data-cl-ggsum]');
        function sum() {
            var total = 0;
            table.querySelectorAll('[data-cl-ggcount]').forEach(function (i) { total += +i.value || 0; });
            var expected = +table.getAttribute('data-total');
            out.textContent = format(out.getAttribute('data-text'), total, expected);
            out.className = 'small mt-2 ' + (total === expected ? 'text-success' : 'text-danger');
        }
        table.addEventListener('input', sum);
        sum();
    }

    if (modal) {
        new MutationObserver(function () {
            var dialog = modal.querySelector('.modal-dialog');
            if (dialog) dialog.classList.toggle('modal-xl', !!modal.querySelector('[data-pt-wide]'));
            [['form[data-cl-form]', initClassForm], ['form[data-cl-generate]', initGenerate],
             ['form[data-cl-promote]', initPromote], ['form[data-cl-gengroups]', initGenerateGroups]].forEach(function (pair) {
                var form = modal.querySelector(pair[0]);
                if (form && !form.dataset.ready) { form.dataset.ready = 'true'; pair[1](form); }
            });
        }).observe(modal, { childList: true, subtree: true });
    }

    if (!root) return;

    // ---- Cards: collapse / expand every level ----------------------------------

    root.addEventListener('click', function (event) {
        if (!event.target.closest('[data-cl-toggle-all]')) return;
        var levels = root.querySelectorAll('[data-cl-level]');
        var open = Array.prototype.some.call(levels, function (d) { return d.open; });
        levels.forEach(function (d) { d.open = !open; });
    });

    // ---- Groups bar --------------------------------------------------------------

    function setOf(el) { return el.closest('[data-cl-set]'); }

    function counts(set) {
        return Array.prototype.map.call(set.querySelectorAll('[data-cl-seg]'), function (s) { return { id: +s.getAttribute('data-cl-seg'), el: s, n: +s.getAttribute('data-count') }; });
    }

    function render(set, items) {
        var classTotal = +set.getAttribute('data-total');
        var sum = items.reduce(function (a, i) { return a + i.n; }, 0);
        var scale = Math.max(classTotal, sum) || 1;
        items.forEach(function (i) {
            i.el.setAttribute('data-count', i.n);
            i.el.style.flexGrow = Math.max(i.n, 0.0001);
            i.el.querySelector('[data-cl-num]').textContent = i.n;
            i.el.querySelector('[data-cl-pct]').textContent = '(' + Math.round(100 * i.n / scale) + '%)';
            var input = set.querySelector('[data-cl-input="' + i.id + '"]');
            if (input && +input.value !== i.n) input.value = i.n;
        });
        var free = set.querySelector('[data-cl-free]');
        if (free) { free.textContent = Math.max(0, classTotal - sum); free.style.flexGrow = Math.max(0, classTotal - sum); free.hidden = classTotal - sum <= 0; }
        var label = set.querySelector('[data-cl-sum]');
        if (label) label.textContent = label.textContent.replace(/^\d+/, String(sum));
        var dirty = items.some(function (i) { return +i.el.getAttribute('data-initial') !== i.n; });
        var bar = set.querySelector('[data-cl-savebar]');
        if (bar) bar.hidden = !dirty;
    }

    function remember(set) {
        set.querySelectorAll('[data-cl-seg]').forEach(function (s) {
            if (!s.hasAttribute('data-initial')) s.setAttribute('data-initial', s.getAttribute('data-count'));
        });
    }

    // Moves students across the separator between the segments before and after it (the total stays the same).
    function shiftHandle(handle, delta) {
        var set = setOf(handle);
        remember(set);
        var items = counts(set);
        var before = handle.previousElementSibling, after = handle.nextElementSibling;
        var a = items.find(function (i) { return i.el === before; }), b = items.find(function (i) { return i.el === after; });
        if (!a || !b) return;
        delta = Math.max(-a.n, Math.min(b.n, delta));
        a.n += delta; b.n -= delta;
        render(set, items);
    }

    var drag = null;
    root.addEventListener('pointerdown', function (event) {
        var handle = event.target.closest('[data-cl-handle]');
        if (!handle) return;
        event.preventDefault();
        var bar = handle.closest('[data-cl-bar]');
        var set = setOf(handle);
        var total = counts(set).reduce(function (a, i) { return a + i.n; }, 0) + (+(set.querySelector('[data-cl-free]') || { textContent: 0 }).textContent || 0);
        drag = { handle: handle, x: event.clientX, perStudent: bar.getBoundingClientRect().width / Math.max(1, total), moved: 0 };
        handle.setPointerCapture(event.pointerId);
        handle.classList.add('is-dragging');
    });
    root.addEventListener('pointermove', function (event) {
        if (!drag) return;
        var steps = Math.round((event.clientX - drag.x) / drag.perStudent);
        if (steps !== drag.moved) {
            shiftHandle(drag.handle, steps - drag.moved);
            drag.moved = steps;
        }
    });
    function endDrag() {
        if (!drag) return;
        drag.handle.classList.remove('is-dragging');
        drag = null;
    }
    root.addEventListener('pointerup', endDrag);
    root.addEventListener('pointercancel', endDrag);
    root.addEventListener('keydown', function (event) {
        var handle = event.target.closest('[data-cl-handle]');
        if (!handle) return;
        if (event.key === 'ArrowRight' || event.key === 'ArrowUp') { event.preventDefault(); shiftHandle(handle, 1); }
        if (event.key === 'ArrowLeft' || event.key === 'ArrowDown') { event.preventDefault(); shiftHandle(handle, -1); }
    });

    // Numeric editing
    root.addEventListener('input', function (event) {
        var input = event.target.closest('[data-cl-input]');
        if (!input) return;
        var set = setOf(input);
        remember(set);
        var items = counts(set);
        var item = items.find(function (i) { return i.id === +input.getAttribute('data-cl-input'); });
        item.n = Math.max(0, Math.min(999, parseInt(input.value, 10) || 0));
        render(set, items);
    });

    root.addEventListener('click', function (event) {
        var save = event.target.closest('[data-cl-savecounts]');
        var reset = event.target.closest('[data-cl-resetcounts]');
        if (reset) {
            var setR = setOf(reset);
            var itemsR = counts(setR);
            itemsR.forEach(function (i) { i.n = +i.el.getAttribute('data-initial'); });
            render(setR, itemsR);
            return;
        }
        if (!save) return;
        var set = setOf(save);
        save.disabled = true;
        postJson(root.getAttribute('data-cl-counts'), {
            setId: +set.getAttribute('data-cl-set'), rowVersion: set.getAttribute('data-rowversion'),
            groups: counts(set).map(function (i) { return { id: i.id, studentCount: i.n }; })
        }).then(function (data) {
            save.disabled = false;
            if (data.error) showError(data.error); else changed(data.message);
        }).catch(function () { window.location.reload(); });
    });

    // The segments are buttons opening the group dialog: no click right after a drag.
    root.addEventListener('click', function (event) {
        if (event.target.closest('[data-cl-handle]')) { event.preventDefault(); event.stopPropagation(); }
    }, true);

    // ---- Room board ------------------------------------------------------------------

    function boardData() {
        var board = root.querySelector('[data-cl-board]');
        if (!board) return null;
        if (!board._data) board._data = JSON.parse(board.getAttribute('data-cl-board'));
        return board._data;
    }

    function overlap(data, a, b) {
        if (a === b) return true;
        return data.overlaps.some(function (p) { return (p[0] === a && p[1] === b) || (p[0] === b && p[1] === a); });
    }

    function fit(data, roomId, classId, students, shiftId) {
        var r = data.rooms[roomId];
        if (!r || !r.active) return 'is-inactive';
        if (r.cap < students) return 'is-small';
        return r.uses.some(function (u) { return u.c !== classId && overlap(data, u.s, shiftId); }) ? 'is-overlap' : 'is-fit';
    }

    function paint(chip) {
        var data = boardData();
        root.querySelectorAll('[data-cl-room]').forEach(function (room) {
            room.classList.remove('is-fit', 'is-overlap', 'is-small', 'is-target');
            if (!chip) return;
            room.classList.add(fit(data, room.getAttribute('data-cl-room'), +chip.getAttribute('data-cl-class'), +chip.getAttribute('data-students'), +chip.getAttribute('data-shift')));
        });
    }

    function assign(classId, roomId) {
        postJson(root.getAttribute('data-cl-assign'), { classId: classId, roomId: roomId })
            .then(function (data) { if (data.error) showError(data.error); else changed(data.message); })
            .catch(function () { window.location.reload(); });
    }

    var dragged = null;
    root.addEventListener('dragstart', function (event) {
        var chip = event.target.closest && event.target.closest('[data-cl-class]');
        if (!chip || chip.getAttribute('draggable') !== 'true') return;
        dragged = chip;
        chip.classList.add('is-dragging');
        event.dataTransfer.effectAllowed = 'move';
        event.dataTransfer.setData('text/plain', chip.getAttribute('data-cl-class'));
        paint(chip);
    });
    root.addEventListener('dragend', function () {
        if (dragged) dragged.classList.remove('is-dragging');
        dragged = null;
        paint(null);
    });
    root.addEventListener('dragover', function (event) {
        var room = event.target.closest && event.target.closest('[data-cl-room]');
        if (!room || !dragged) return;
        if (room.classList.contains('is-small') || room.classList.contains('is-inactive')) { event.dataTransfer.dropEffect = 'none'; return; }
        event.preventDefault();
        event.dataTransfer.dropEffect = 'move';
        root.querySelectorAll('.cl-room.is-target').forEach(function (r) { if (r !== room) r.classList.remove('is-target'); });
        room.classList.add('is-target');
    });
    root.addEventListener('drop', function (event) {
        var room = event.target.closest && event.target.closest('[data-cl-room]');
        if (!room || !dragged) return;
        event.preventDefault();
        if (room.classList.contains('is-small') || room.classList.contains('is-inactive')) return;
        assign(+dragged.getAttribute('data-cl-class'), +room.getAttribute('data-cl-room'));
    });
    // Hover / focus on a class shows the fit of the rooms too (no dragging needed).
    root.addEventListener('focusin', function (event) {
        var chip = event.target.closest && event.target.closest('[data-cl-class]');
        if (chip && root.querySelector('[data-cl-board]')) paint(chip);
    });
    root.addEventListener('click', function (event) {
        var remove = event.target.closest('[data-cl-unassign]');
        if (remove) assign(+remove.getAttribute('data-cl-unassign'), null);
    });
    // The selector of a class: assigned as soon as it is chosen (the button remains for keyboard users without changes).
    root.addEventListener('change', function (event) {
        var select = event.target.closest('[data-cl-roomselect]');
        if (!select) return;
        var chip = select.closest('[data-cl-class]');
        assign(+chip.getAttribute('data-cl-class'), select.value ? +select.value : null);
    });
})();
