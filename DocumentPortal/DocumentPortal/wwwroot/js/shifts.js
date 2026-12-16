// ---------------------------------------------------------------------------
// Timetable › Shifts and time slots: the shift dialog (live preview), the
// interactive time slot editor (timeline + table sharing one editing state),
// the default shift of the levels and the copy / regenerate dialogs.
// All the times are computed by shift-engine.js (same rules as the server).
// Nothing is saved before "Save"; the server checks every program again.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var E = window.ptShiftEngine;
    var root = document.querySelector('[data-pt-live]');
    if (!E) return;

    // ---- helpers ---------------------------------------------------------------------------

    function format(template, args) {
        return (template || '').replace(/\{(\d+)\}/g, function (m, i) { return args[+i] === undefined ? m : args[+i]; });
    }

    function esc(text) {
        return String(text === null || text === undefined ? '' : text)
            .replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function duration(min) {
        if (min < 60) return min + ' min';
        return Math.floor(min / 60) + ' h' + (min % 60 ? ' ' + (min % 60 < 10 ? '0' : '') + (min % 60) : '');
    }

    function range(s, e) { return E.fmt(s) + '–' + E.fmt(e); }

    function postJson(url, token, body) {
        return fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'XMLHttpRequest', 'RequestVerificationToken': token },
            body: JSON.stringify(body)
        }).then(function (r) {
            var type = r.headers.get('Content-Type') || '';
            if (type.indexOf('application/json') === -1) throw new Error(r.status);
            return r.json().then(function (data) { data.ok = r.ok; return data; });
        });
    }

    function changed(message) {
        document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: message } }));
    }

    function toSlots(list) { return (list || []).map(function (x) { return { n: x[0], s: x[1], e: x[2], m: !!x[3] }; }); }

    function paramsOf(data) {
        var specials = {};
        (data.specials || []).forEach(function (b) { specials[b.after] = b.duration; });
        return { start: data.start, lesson: data.lesson, brk: data.brk, count: data.count, specials: specials };
    }

    // ==========================================================================================
    // Interactive editor
    // ==========================================================================================

    var NAME_WIDTH = 190;
    var ZOOMS = [0.5, 0.75, 1, 1.5, 2, 3, 4, 6, 8];
    var ed = null;

    function editorNode() { return root && root.querySelector('[data-sh-editor]'); }

    /** Editing state of a shift: the standard program and the custom days, each { params, anchors, names? }. */
    function buildShiftState(data) {
        var params = paramsOf(data);
        var names = {};
        (data.specials || []).forEach(function (b) { if (b.name) names[b.after] = b.name; });
        var std = toSlots(data.programs['0']);
        var state = { std: { params: params, anchors: E.fixedPoints(params, std) }, names: names, days: {} };
        Object.keys(data.programs).forEach(function (key) {
            if (key === '0') return;
            var slots = toSlots(data.programs[key]);
            var p = E.derive(slots, params);
            state.days[key] = { params: p, anchors: E.fixedPoints(p, slots) };
        });
        return state;
    }

    function initEditor(node) {
        var data = JSON.parse(node.querySelector('[data-sh-data]').textContent);
        var labels = JSON.parse(node.querySelector('[data-sh-labels]').textContent);
        ed = {
            node: node, labels: labels, canEdit: node.getAttribute('data-can-edit') === 'true',
            year: +node.getAttribute('data-year'), saveUrl: node.getAttribute('data-save'),
            token: node.querySelector('input[name="__RequestVerificationToken"]').value,
            meta: data.shifts, days: data.days, state: {}, initial: {}, undo: [], redo: [],
            day: 0, selected: +node.getAttribute('data-selected') || (data.shifts[0] && data.shifts[0].id), zoom: null,
            recalc: true, problems: null, saving: false
        };
        data.shifts.forEach(function (s) {
            ed.state[s.id] = buildShiftState(s);
            ed.initial[s.id] = JSON.stringify(ed.state[s.id]);
        });
        renderAll();
        fit(1);
    }

    function L(key) { return ed.labels[key] || key; }
    function meta(id) { return ed.meta.filter(function (m) { return m.id === id; })[0]; }
    function snapshot() { return JSON.stringify(ed.state); }
    function dirtyIds() { return ed.meta.filter(function (m) { return JSON.stringify(ed.state[m.id]) !== ed.initial[m.id]; }).map(function (m) { return m.id; }); }
    function isDirty() { return !!ed && dirtyIds().length > 0; }

    /** Program edited for a shift on the selected day (null: the day uses the standard program). */
    function program(id, day) {
        var st = ed.state[id];
        return day ? (st.days[day] || null) : st.std;
    }

    function effective(id, day) {
        var st = ed.state[id];
        return { program: (day && st.days[day]) || st.std, inherited: !!day && !st.days[day] };
    }

    function compute(prog) {
        var result = E.generate(prog.params, prog.anchors);
        var bad = {};
        result.conflicts.forEach(function (c) { bad[c.n] = true; });
        result.slots.forEach(function (s) { if (s.e <= s.s) bad[s.n] = true; });
        return { slots: result.slots, conflicts: result.conflicts, bad: bad };
    }

    function commit(mutate) {
        var before = snapshot();
        mutate();
        if (snapshot() !== before) {
            ed.undo.push(before);
            ed.redo = [];
            ed.problems = null;
        }
        renderAll();
    }

    function restore(json) {
        ed.state = JSON.parse(json);
        ed.problems = null;
        renderAll();
    }

    // ---- operations on a program (pure state changes) -----------------------------------------

    function setLesson(prog, n, s, e, recalc) {
        var slots = compute(prog).slots;
        // Without recalculation the next lesson keeps its place.
        if (!recalc && n < prog.params.count && !prog.anchors[n + 1]) prog.anchors[n + 1] = [slots[n].s, slots[n].e];
        prog.anchors[n] = [s, e];
    }

    function setBreak(prog, n, d, recalc, names) {
        var slots = compute(prog).slots;
        var next = slots[n];
        if (!next) return;
        var ns = slots[n - 1].e + d;
        if (prog.anchors[n + 1]) {
            prog.anchors[n + 1] = [ns, recalc ? ns + (next.e - next.s) : next.e];
        } else if (recalc) {
            // The break becomes (or stops being) a special break of the program.
            if (d === prog.params.brk) {
                delete prog.params.specials[n];
                if (names) delete names[n];
            } else prog.params.specials[n] = d;
        } else {
            prog.anchors[n + 1] = [ns, next.e];
        }
    }

    function move(prog, delta) {
        prog.params.start += delta;
        Object.keys(prog.anchors).forEach(function (k) { prog.anchors[k] = [prog.anchors[k][0] + delta, prog.anchors[k][1] + delta]; });
    }

    function setCount(prog, count, names) {
        prog.params.count = count;
        Object.keys(prog.anchors).forEach(function (k) { if (+k > count) delete prog.anchors[k]; });
        Object.keys(prog.params.specials).forEach(function (k) {
            if (+k >= count) {
                delete prog.params.specials[k];
                if (names) delete names[k];
            }
        });
    }

    function cloneProgram(prog) { return JSON.parse(JSON.stringify(prog)); }

    // ---- rendering ------------------------------------------------------------------------------

    function renderAll() {
        if (!ed) return;
        renderDays();
        renderTimeline();
        renderPanel();
        renderToolbar();
    }

    function renderDays() {
        var st = ed.state[ed.selected];
        ed.node.querySelectorAll('[data-sh-days] [data-day]').forEach(function (b) {
            var day = +b.getAttribute('data-day');
            var on = day === ed.day;
            b.classList.toggle('active', on);
            b.setAttribute('aria-pressed', on ? 'true' : 'false');
            b.classList.toggle('has-custom', !!(st && day && st.days[day]));
        });
    }

    function renderToolbar() {
        var count = dirtyIds().length;
        var box = ed.node.querySelector('[data-sh-dirty]');
        if (box) {
            box.hidden = count === 0;
            ed.node.querySelector('[data-sh-dirty-count]').textContent = count;
        }
        var q = function (sel) { return ed.node.querySelector(sel); };
        if (q('[data-sh-save]')) q('[data-sh-save]').disabled = count === 0 || ed.saving;
        if (q('[data-sh-discard]')) q('[data-sh-discard]').disabled = count === 0;
        if (q('[data-sh-undo]')) q('[data-sh-undo]').disabled = ed.undo.length === 0;
        if (q('[data-sh-redo]')) q('[data-sh-redo]').disabled = ed.redo.length === 0;
        var auto = q('[data-sh-auto]');
        if (auto) {
            var prog = program(ed.selected, ed.day);
            auto.disabled = !prog || Object.keys(prog.anchors).length === 0;
        }
    }

    function rowsData() {
        return ed.meta.map(function (m) {
            var eff = effective(m.id, ed.day);
            var c = compute(eff.program);
            return { meta: m, inherited: eff.inherited, program: eff.program, slots: c.slots, bad: c.bad };
        });
    }

    function bounds(rows) {
        var min = Infinity, max = -Infinity;
        rows.forEach(function (r) { r.slots.forEach(function (s) { min = Math.min(min, s.s); max = Math.max(max, s.e); }); });
        if (min === Infinity) { min = 8 * 60; max = 14 * 60; }
        return { from: Math.max(0, Math.floor((min - 15) / 60) * 60), to: Math.min(24 * 60, Math.ceil((max + 15) / 60) * 60) };
    }

    /** Fits the whole range in the visible width; the first display keeps at least 1 px per minute (scroll on small screens). */
    function fit(minimum) {
        if (!ed) return;
        var tl = ed.node.querySelector('[data-sh-timeline]');
        var b = bounds(rowsData());
        var width = Math.max(120, tl.clientWidth - nameWidth() - 24);
        ed.zoom = Math.max(minimum || 0.3, Math.min(8, width / (b.to - b.from)));
        renderTimeline();
    }

    function nameWidth() {
        var corner = ed.node.querySelector('.sh-tl__corner');
        return corner ? corner.offsetWidth : NAME_WIDTH;
    }

    function zoomBy(step) {
        var current = ed.zoom || 2;
        var index = 0;
        for (var i = 0; i < ZOOMS.length; i++) if (ZOOMS[i] <= current + 0.001) index = i;
        if (step > 0 && ZOOMS[index] < current - 0.001) index--; // between two levels
        index = Math.max(0, Math.min(ZOOMS.length - 1, index + step));
        ed.zoom = ZOOMS[index];
        renderTimeline();
    }

    function overlapsOf(rows) {
        var bands = {};
        rows.forEach(function (r) { bands[r.meta.id] = []; });
        for (var i = 0; i < rows.length; i++) {
            for (var j = i + 1; j < rows.length; j++) {
                rows[i].slots.forEach(function (a) {
                    rows[j].slots.forEach(function (b) {
                        var minutes = E.overlap(a, b);
                        if (minutes <= 0) return;
                        var s = Math.max(a.s, b.s), e = Math.min(a.e, b.e);
                        bands[rows[i].meta.id].push({ s: s, e: e, text: format(L('overlapWith'), [rows[j].meta.code, b.n, range(b.s, b.e), minutes]) });
                        bands[rows[j].meta.id].push({ s: s, e: e, text: format(L('overlapWith'), [rows[i].meta.code, a.n, range(a.s, a.e), minutes]) });
                    });
                });
            }
        }
        return bands;
    }

    function renderTimeline() {
        var tl = ed.node.querySelector('[data-sh-timeline]');
        var rows = rowsData();
        var b = bounds(rows);
        var ppm = ed.zoom || 2;
        var width = Math.round((b.to - b.from) * ppm);
        var x = function (m) { return Math.round((m - b.from) * ppm); };
        var minor = ppm >= 4 ? 5 : ppm >= 1.5 ? 15 : 30;
        var html = [];
        html.push('<div class="sh-tl__inner" style="width:' + (nameWidth() + width + 2) + 'px">');
        // Axis
        html.push('<div class="sh-tl__axis"><div class="sh-tl__corner">' + esc(ed.day ? dayName(ed.day) : L('standard')) + '</div>');
        html.push('<div class="sh-tl__scale" style="width:' + width + 'px">');
        var labelEvery = Math.max(1, Math.ceil(44 / (ppm * 60))) * 60;
        for (var m = b.from; m <= b.to; m += minor) {
            var hour = m % 60 === 0;
            var label = hour && (m - b.from) % labelEvery === 0;
            html.push('<span class="sh-tl__tick' + (hour ? ' is-hour' : '') + '" style="left:' + x(m) + 'px">' + (label ? '<span>' + E.fmt(m) + '</span>' : '') + '</span>');
        }
        html.push('</div></div>');
        var bands = overlapsOf(rows);
        rows.forEach(function (r) {
            var m = r.meta;
            var selected = m.id === ed.selected;
            var editable = selected && ed.canEdit && !r.inherited;
            html.push('<div class="sh-tl__row' + (selected ? ' is-selected' : '') + (m.isActive ? '' : ' is-inactive') + (r.inherited ? ' is-inherited' : '') +
                '" data-shift="' + m.id + '" style="--sh-color:' + esc(m.color) + '">');
            html.push('<div class="sh-tl__name" title="' + esc(L('select')) + '">');
            if (editable) html.push('<span class="sh-tl__move" data-sh-move title="' + esc(L('moveShift')) + '" aria-hidden="true"><i class="bi bi-grip-vertical"></i></span>');
            html.push('<span class="pt-swatch" style="background:' + esc(m.color) + '"></span><span class="sh-tl__code">' + esc(m.code) + '</span> <span class="sh-tl__label">' + esc(m.name) + '</span>');
            if (r.slots.length) html.push('<span class="sh-tl__range">' + range(r.slots[0].s, r.slots[r.slots.length - 1].e) + '</span>');
            if (r.inherited) html.push('<span class="sh-tl__note">' + esc(L('inherited')) + '</span>');
            else if (ed.day) html.push('<span class="sh-tl__note is-custom">' + esc(L('custom')) + '</span>');
            if (!m.isActive) html.push('<span class="sh-tl__note">' + esc(L('inactive')) + '</span>');
            html.push('</div>');
            html.push('<div class="sh-tl__track" style="width:' + width + 'px">');
            bands[m.id].forEach(function (band) {
                html.push('<div class="sh-ovl" style="left:' + x(band.s) + 'px;width:' + Math.max(2, x(band.e) - x(band.s)) + 'px" title="' + esc(band.text) + '"></div>');
            });
            r.slots.forEach(function (s, i) {
                var w = Math.max(2, x(s.e) - x(s.s));
                var size = w < 38 ? ' is-narrow' : w < 78 ? ' is-mid' : '';
                var title = L('lesson') + ' ' + s.n + ': ' + range(s.s, s.e) + ' (' + (s.e - s.s) + ' ' + L('minutes') + ')' + (s.m ? ' · ' + L('manual') : '');
                html.push('<div class="sh-seg sh-seg--lesson' + size + (s.m ? ' is-manual' : '') + (r.bad[s.n] ? ' is-error' : '') +
                    '" data-kind="lesson" data-n="' + s.n + '" style="left:' + x(s.s) + 'px;width:' + w + 'px" title="' + esc(title) + '"' +
                    (editable ? ' tabindex="0" role="button"' : '') + '>');
                html.push('<span class="sh-seg__no">' + s.n + '</span><span class="sh-seg__time">' + E.fmt(s.s) + '<span class="sh-seg__end">–' + E.fmt(s.e) + '</span></span><span class="sh-seg__dur">' + (s.e - s.s) + ' min</span>');
                if (s.m) html.push('<i class="bi bi-pencil-fill sh-seg__icon" aria-hidden="true"></i>');
                if (editable) html.push('<span class="sh-seg__handle" data-sh-resize title="' + esc(L('resize')) + '"></span>');
                html.push('</div>');
                var next = r.slots[i + 1];
                if (next && next.s > s.e) {
                    var special = Object.prototype.hasOwnProperty.call(r.program.params.specials, s.n);
                    var gap = next.s - s.e;
                    var btitle = (special ? L('specialBreak') : L('break')) + ': ' + range(s.e, next.s) + ' (' + gap + ' ' + L('minutes') + ')';
                    html.push('<div class="sh-seg sh-seg--break' + (special ? ' is-special' : '') + '" data-kind="break" data-n="' + s.n + '" style="left:' + x(s.e) +
                        'px;width:' + Math.max(2, x(next.s) - x(s.e)) + 'px" title="' + esc(btitle) + '"' + (editable ? ' tabindex="0" role="button"' : '') + '>');
                    if (editable) html.push('<span class="sh-seg__handle" data-sh-resize title="' + esc(L('resize')) + '"></span>');
                    html.push('</div>');
                }
            });
            html.push('</div></div>');
        });
        html.push('</div>');
        var scrollLeft = tl.scrollLeft;
        tl.innerHTML = html.join('');
        tl.scrollLeft = scrollLeft;
        ed.bounds = b;
    }

    function dayName(day) {
        var d = ed.days.filter(function (x) { return x.day === day; })[0];
        return d ? d.name : String(day);
    }

    // ---- panel of the selected shift: parameters, day program, table ---------------------------

    function renderPanel() {
        var panel = ed.node.querySelector('[data-sh-panel]');
        var focusKey = document.activeElement && panel.contains(document.activeElement) ? document.activeElement.getAttribute('data-focus') : null;
        var m = meta(ed.selected);
        if (!m) { panel.innerHTML = '<p class="text-muted">' + esc(L('noShift')) + '</p>'; return; }
        var prog = program(m.id, ed.day);
        var eff = effective(m.id, ed.day);
        var c = compute(eff.program);
        var t = E.totals(c.slots);
        var html = [];
        var label = ed.day ? dayName(ed.day) + ' – ' + (prog ? L('custom') : L('inherited')) : L('standard');
        html.push('<div class="sh-panel__head" style="--sh-color:' + esc(m.color) + '"><h3 class="h5 m-0"><span class="pt-swatch" style="background:' + esc(m.color) + '"></span> ' +
            esc(m.name) + ' <span class="pt-tag">' + esc(m.code) + '</span></h3><span class="sh-panel__program">' + esc(label) + '</span>');
        if (t.start !== null) html.push('<span class="sh-panel__totals">' + esc(format(L('totals'), [duration(t.lessons), duration(t.breaks), duration(t.span), E.fmt(t.end)])) + '</span>');
        if (!ed.canEdit) html.push('<span class="pt-badge pt-badge--soft">' + esc(L('readOnly')) + '</span>');
        html.push('</div>');

        var editable = ed.canEdit && !!prog;
        if (ed.day && !prog) {
            html.push('<div class="sh-panel__inherit"><p class="m-0">' + esc(format(L('dayUsesStandard'), [dayName(ed.day)])) + '</p>');
            if (ed.canEdit) {
                html.push('<div class="d-flex flex-wrap gap-2 align-items-center"><button type="button" class="btn btn-sm btn-primary" data-sh-custom-on>' +
                    '<i class="bi bi-calendar-plus" aria-hidden="true"></i> ' + esc(format(L('enableCustom'), [dayName(ed.day)])) + '</button>' + copySelect(m.id, 'data-sh-custom-from') + '</div>');
            }
            html.push('</div>');
        } else if (editable) {
            html.push(paramsBar(m.id, prog));
            if (ed.day) html.push(dayTools(m.id));
        }
        html.push(table(m.id, eff.program, c, editable));
        panel.innerHTML = html.join('');
        if (focusKey) {
            var again = panel.querySelector('[data-focus="' + focusKey + '"]');
            if (again) again.focus();
        }
    }

    function copySelect(id, attr) {
        var st = ed.state[id];
        var options = ['<option value="0">' + esc(L('copyStandard')) + '</option>'];
        ed.days.forEach(function (d) { if (d.day !== ed.day && st.days[d.day]) options.push('<option value="' + d.day + '">' + esc(d.name) + '</option>'); });
        return '<label class="d-inline-flex align-items-center gap-1 small">' + esc(L('copyFrom')) + ' <select class="form-select form-select-sm w-auto" ' + attr + '>' +
            '<option value=""></option>' + options.join('') + '</select></label>';
    }

    function paramsBar(id, prog) {
        var p = prog.params;
        var names = ed.day ? {} : ed.state[id].names;
        var html = ['<div class="sh-params"><div class="sh-params__fields">'];
        html.push(field('start', L('startTime'), '<input type="time" step="60" class="form-control form-control-sm" data-sh-p="start" data-focus="p-start" value="' + E.fmt(p.start) + '" />'));
        html.push(field('lesson', L('lessonMinutes'), '<input type="number" min="1" max="180" class="form-control form-control-sm" data-sh-p="lesson" data-focus="p-lesson" value="' + p.lesson + '" />'));
        html.push(field('brk', L('breakMinutes'), '<input type="number" min="0" max="180" class="form-control form-control-sm" data-sh-p="brk" data-focus="p-brk" value="' + p.brk + '" />'));
        html.push(field('count', L('count'), '<input type="number" min="1" max="14" class="form-control form-control-sm" data-sh-p="count" data-focus="p-count" value="' + p.count + '" />'));
        html.push('</div><div class="sh-params__specials"><span class="small text-muted">' + esc(L('specials')) + ':</span>');
        Object.keys(p.specials).map(Number).sort(function (a, b) { return a - b; }).forEach(function (after) {
            html.push('<span class="sh-special" data-after="' + after + '">' + esc(L('after')) +
                ' <input type="number" min="1" max="' + (p.count - 1) + '" class="form-control form-control-sm" data-sh-sp="after" data-focus="sa-' + after + '" value="' + after + '" aria-label="' + esc(L('after')) + '" />' +
                ' <input type="number" min="0" max="180" class="form-control form-control-sm" data-sh-sp="duration" data-focus="sd-' + after + '" value="' + p.specials[after] + '" aria-label="' + esc(L('duration')) + '" /> ' + esc(L('minutes')) +
                (ed.day ? '' : ' <input type="text" maxlength="50" class="form-control form-control-sm sh-special__name" data-sh-sp="name" data-focus="sn-' + after + '" value="' + esc(names[after] || '') + '" aria-label="' + esc(L('specialBreak')) + '" />') +
                ' <button type="button" class="btn btn-sm btn-link text-danger p-0" data-sh-sp-remove title="' + esc(L('remove')) + '" aria-label="' + esc(L('remove')) + '"><i class="bi bi-x-lg"></i></button></span>');
        });
        if (p.count > 1) html.push('<button type="button" class="btn btn-sm btn-outline-secondary" data-sh-sp-add><i class="bi bi-plus-lg" aria-hidden="true"></i> ' + esc(L('addSpecial')) + '</button>');
        html.push('</div><p class="small text-muted m-0">' + esc(L('paramsNote')) + '</p>');
        html.push('<label class="form-check small m-0"><input type="checkbox" class="form-check-input" data-sh-recalc' + (ed.recalc ? ' checked' : '') + ' /> ' + esc(L('recalc')) + '</label>');
        html.push('</div>');
        return html.join('');
    }

    function field(name, label, input) {
        return '<label class="sh-params__field"><span>' + esc(label) + '</span>' + input + '</label>';
    }

    function dayTools(id) {
        var html = ['<div class="sh-daytools">', copySelect(id, 'data-sh-copy-from')];
        var others = ed.days.filter(function (d) { return d.day !== ed.day; });
        if (others.length) {
            html.push('<details class="sh-daytools__apply"><summary class="btn btn-sm btn-outline-secondary">' + esc(L('applyTo')) + '…</summary><div class="sh-daytools__menu">');
            others.forEach(function (d) {
                html.push('<label class="form-check form-check-inline small"><input type="checkbox" class="form-check-input" data-sh-apply-day="' + d.day + '" /> ' + esc(d.name) + '</label>');
            });
            html.push('<button type="button" class="btn btn-sm btn-primary" data-sh-apply>' + esc(L('applyToButton')) + '</button></div></details>');
        }
        html.push('<button type="button" class="btn btn-sm btn-outline-danger" data-sh-custom-off><i class="bi bi-arrow-return-left" aria-hidden="true"></i> ' + esc(L('backToStandard')) + '</button>');
        html.push('</div>');
        return html.join('');
    }

    function table(id, prog, c, editable) {
        var problems = {};
        if (ed.problems) ed.problems.forEach(function (p) {
            if (p.shiftId === id && (p.day || 0) === ed.day && p.lessonNo) problems[p.lessonNo] = p.message;
        });
        var html = ['<div class="table-responsive"><table class="table table-sm align-middle sh-table"><thead><tr>',
            '<th>' + esc(L('lessonNo')) + '</th><th>' + esc(L('start')) + '</th><th>' + esc(L('end')) + '</th><th>' + esc(L('lessonDuration')) + '</th>',
            '<th>' + esc(L('breakAfter')) + '</th><th>' + esc(L('manual')) + '</th>' + (editable ? '<th>' + esc(L('actions')) + '</th>' : '') + '</tr></thead><tbody>'];
        c.slots.forEach(function (s, i) {
            var next = c.slots[i + 1];
            var gap = next ? next.s - s.e : null;
            var special = Object.prototype.hasOwnProperty.call(prog.params.specials, s.n);
            var bad = c.bad[s.n] || problems[s.n];
            html.push('<tr data-n="' + s.n + '" class="' + (s.m ? 'is-manual' : '') + (bad ? ' is-error' : '') + '">');
            html.push('<th scope="row">' + s.n + '</th>');
            if (editable) {
                html.push('<td><input type="time" step="60" class="form-control form-control-sm" data-sh-t="s" data-focus="ts-' + s.n + '" value="' + E.fmt(s.s) + '" aria-label="' + esc(L('lesson') + ' ' + s.n + ' – ' + L('start')) + '" /></td>');
                html.push('<td><input type="time" step="60" class="form-control form-control-sm" data-sh-t="e" data-focus="te-' + s.n + '" value="' + E.fmt(s.e) + '" aria-label="' + esc(L('lesson') + ' ' + s.n + ' – ' + L('end')) + '" /></td>');
            } else {
                html.push('<td>' + E.fmt(s.s) + '</td><td>' + E.fmt(s.e) + '</td>');
            }
            html.push('<td>' + (s.e - s.s) + ' ' + esc(L('minutes')) + '</td>');
            if (gap === null) html.push('<td class="text-muted">—</td>');
            else if (editable) html.push('<td><input type="number" min="0" max="180" class="form-control form-control-sm' + (special ? ' is-special' : '') + '" data-sh-t="b" data-focus="tb-' + s.n + '" value="' + gap + '" aria-label="' + esc(L('breakAfter') + ' ' + s.n) + '" /></td>');
            else html.push('<td' + (special ? ' class="sh-table__special"' : '') + '>' + gap + ' ' + esc(L('minutes')) + '</td>');
            html.push('<td>' + (s.m ? '<i class="bi bi-pencil-square text-warning-emphasis" title="' + esc(L('manual')) + '"></i><span class="visually-hidden">' + esc(L('manual')) + '</span>' : '') + '</td>');
            if (editable) {
                html.push('<td>' + (s.m ? '<button type="button" class="btn btn-sm btn-link p-0" data-sh-revert title="' + esc(L('revertTitle')) + '"><i class="bi bi-arrow-counterclockwise" aria-hidden="true"></i> ' + esc(L('revert')) + '</button>' : '') + '</td>');
            }
            html.push('</tr>');
            if (bad) {
                var text = problems[s.n] || conflictText(c, s.n);
                if (text) html.push('<tr class="sh-table__problem"><td colspan="' + (editable ? 7 : 6) + '">' + esc(text) + '</td></tr>');
            }
        });
        html.push('</tbody></table></div>');
        if (editable) {
            html.push('<div class="d-flex gap-2"><button type="button" class="btn btn-sm btn-outline-secondary" data-sh-add-lesson' + (prog.params.count >= E.MAX_LESSONS ? ' disabled' : '') + '><i class="bi bi-plus-lg" aria-hidden="true"></i> ' + esc(L('addLesson')) + '</button>');
            html.push('<button type="button" class="btn btn-sm btn-outline-secondary" data-sh-remove-lesson' + (prog.params.count <= 1 ? ' disabled' : '') + '><i class="bi bi-dash-lg" aria-hidden="true"></i> ' + esc(L('removeLesson')) + '</button></div>');
        }
        return html.join('');
    }

    function conflictText(c, n) {
        var conflict = c.conflicts.filter(function (x) { return x.n === n; })[0];
        if (conflict && conflict.kind === 'overlap') return format(L('conflict'), [n, range(conflict.s, conflict.e), conflict.on, range(conflict.os, conflict.oe)]);
        if (conflict) return format(L('midnight'), [n]);
        return '';
    }

    // ---- popover (click on a lesson or a break) -------------------------------------------------

    function closePopover() {
        var pop = ed && ed.node.querySelector('.sh-pop');
        if (pop) pop.remove();
    }

    function openPopover(seg) {
        closePopover();
        var id = ed.selected;
        var prog = program(id, ed.day);
        if (!prog) return;
        var c = compute(prog);
        var n = +seg.getAttribute('data-n');
        var kind = seg.getAttribute('data-kind');
        var s = c.slots[n - 1];
        var pop = document.createElement('div');
        pop.className = 'sh-pop';
        pop.setAttribute('role', 'dialog');
        var html = [];
        if (kind === 'lesson') {
            html.push('<div class="sh-pop__title">' + esc(L('lesson')) + ' ' + n + (s.m ? ' <span class="pt-badge pt-badge--soft">' + esc(L('manual')) + '</span>' : '') + '</div>');
            html.push('<div class="sh-pop__grid"><label>' + esc(L('start')) + '<input type="time" step="60" class="form-control form-control-sm" data-pop="s" value="' + E.fmt(s.s) + '" /></label>');
            html.push('<label>' + esc(L('end')) + '<input type="time" step="60" class="form-control form-control-sm" data-pop="e" value="' + E.fmt(s.e) + '" /></label></div>');
            html.push('<div class="small">' + esc(L('duration')) + ': <strong data-pop-duration>' + (s.e - s.s) + '</strong> ' + esc(L('minutes')) + '</div>');
        } else {
            var next = c.slots[n];
            html.push('<div class="sh-pop__title">' + esc(L('break')) + ' ' + esc(L('after')) + ' ' + n + ' (' + range(s.e, next.s) + ')</div>');
            html.push('<label>' + esc(L('duration')) + ' (' + esc(L('minutes')) + ')<input type="number" min="0" max="180" class="form-control form-control-sm" data-pop="d" value="' + (next.s - s.e) + '" /></label>');
        }
        html.push('<label class="form-check small mt-1"><input type="checkbox" class="form-check-input" data-pop="recalc"' + (ed.recalc ? ' checked' : '') + ' /> ' + esc(L('recalc')) + '</label>');
        html.push('<div class="sh-pop__error text-danger small" hidden></div>');
        html.push('<div class="sh-pop__actions">');
        if (kind === 'lesson' && s.m) html.push('<button type="button" class="btn btn-sm btn-link" data-pop-revert>' + esc(L('revert')) + '</button>');
        html.push('<button type="button" class="btn btn-sm btn-outline-secondary" data-pop-close>' + esc(L('close')) + '</button>');
        html.push('<button type="button" class="btn btn-sm btn-primary" data-pop-apply>' + esc(L('apply')) + '</button></div>');
        pop.innerHTML = html.join('');
        pop.dataset.kind = kind;
        pop.dataset.n = n;
        ed.node.appendChild(pop);
        var rect = seg.getBoundingClientRect(), host = ed.node.getBoundingClientRect();
        var left = Math.min(rect.left - host.left, host.width - pop.offsetWidth - 8);
        pop.style.left = Math.max(0, left) + 'px';
        pop.style.top = (rect.bottom - host.top + 6) + 'px';
        var first = pop.querySelector('input');
        if (first) first.focus();
    }

    function applyPopover(pop) {
        var n = +pop.dataset.n;
        var recalc = pop.querySelector('[data-pop="recalc"]').checked;
        ed.recalc = recalc;
        var error = pop.querySelector('.sh-pop__error');
        if (pop.dataset.kind === 'lesson') {
            var s = E.parse(pop.querySelector('[data-pop="s"]').value), e = E.parse(pop.querySelector('[data-pop="e"]').value);
            if (s === null || e === null || e <= s) {
                error.textContent = L('end') + ' > ' + L('start');
                error.hidden = false;
                return;
            }
            closePopover();
            commit(function () { setLesson(program(ed.selected, ed.day), n, s, e, recalc); });
        } else {
            var d = parseInt(pop.querySelector('[data-pop="d"]').value, 10);
            if (isNaN(d) || d < 0 || d > 180) { error.textContent = '0–180'; error.hidden = false; return; }
            closePopover();
            commit(function () { setBreak(program(ed.selected, ed.day), n, d, recalc, ed.day ? null : ed.state[ed.selected].names); });
        }
    }

    // ---- drag: right edge of a lesson or break, or the whole program ----------------------------

    var drag = null;

    function startDrag(event, mode, seg) {
        var prog = program(ed.selected, ed.day);
        if (!prog || !ed.canEdit) return;
        event.preventDefault();
        var c = compute(prog);
        var n = seg ? +seg.getAttribute('data-n') : 0;
        drag = {
            mode: mode, kind: seg ? seg.getAttribute('data-kind') : null, n: n, x: event.clientX, base: snapshot(), moved: false,
            slot: n ? c.slots[n - 1] : null, next: n ? c.slots[n] : null, pointer: event.pointerId, tip: null
        };
        (seg || event.target).setPointerCapture && (seg || event.target).setPointerCapture(event.pointerId);
        document.body.classList.add('sh-dragging');
    }

    function dragDelta(event) {
        var minutes = (event.clientX - drag.x) / (ed.zoom || 2);
        return Math.round(minutes / 5) * 5;
    }

    function moveDrag(event) {
        if (!drag) return;
        var delta = dragDelta(event);
        if (!drag.moved && Math.abs(event.clientX - drag.x) < 3) return;
        drag.moved = true;
        ed.state = JSON.parse(drag.base);
        var prog = program(ed.selected, ed.day);
        var text;
        if (drag.mode === 'move') {
            var first = compute(prog).slots[0];
            delta = Math.max(-first.s, delta);
            move(prog, delta);
            text = (delta >= 0 ? '+' : '') + delta + ' ' + L('minutes') + ' → ' + E.fmt(first.s + delta);
        } else if (drag.kind === 'lesson') {
            var length = Math.max(5, drag.slot.e - drag.slot.s + delta);
            setLesson(prog, drag.n, drag.slot.s, drag.slot.s + length, true);
            text = L('lesson') + ' ' + drag.n + ': ' + length + ' ' + L('minutes');
        } else {
            var gap = Math.max(0, Math.min(180, drag.next.s - drag.slot.e + delta));
            setBreak(prog, drag.n, gap, true, ed.day ? null : ed.state[ed.selected].names);
            text = L('break') + ': ' + gap + ' ' + L('minutes');
        }
        renderTimeline();
        renderPanel();
        showTip(event, text);
    }

    function showTip(event, text) {
        var tip = ed.node.querySelector('.sh-tip');
        if (!tip) {
            tip = document.createElement('div');
            tip.className = 'sh-tip';
            ed.node.appendChild(tip);
        }
        var host = ed.node.getBoundingClientRect();
        tip.textContent = text;
        tip.style.left = (event.clientX - host.left + 12) + 'px';
        tip.style.top = (event.clientY - host.top - 32) + 'px';
    }

    function endDrag(event) {
        if (!drag) return;
        var d = drag;
        drag = null;
        document.body.classList.remove('sh-dragging');
        var tip = ed.node.querySelector('.sh-tip');
        if (tip) tip.remove();
        if (!d.moved) {
            ed.state = JSON.parse(d.base);
            if (d.mode === 'resize') {
                var seg = ed.node.querySelector('.sh-tl__row.is-selected .sh-seg[data-kind="' + d.kind + '"][data-n="' + d.n + '"]');
                if (seg) openPopover(seg);
            }
            return;
        }
        if (snapshot() !== d.base) {
            ed.undo.push(d.base);
            ed.redo = [];
            ed.problems = null;
        }
        renderAll();
    }

    // ---- save ------------------------------------------------------------------------------------

    function slotsOut(prog) {
        return compute(prog).slots.map(function (s) { return { lessonNo: s.n, start: s.s, end: s.e, manual: s.m }; });
    }

    function save() {
        var ids = dirtyIds();
        if (!ids.length) return;
        var invalid = ids.some(function (id) {
            var st = ed.state[id];
            var programs = [st.std].concat(Object.keys(st.days).map(function (d) { return st.days[d]; }));
            return programs.some(function (p) { return Object.keys(compute(p).bad).length > 0; });
        });
        var box = ed.node.querySelector('[data-sh-errors]');
        if (invalid) {
            box.textContent = L('invalid');
            box.hidden = false;
            box.scrollIntoView({ block: 'nearest' });
            return;
        }
        var body = {
            schoolYearId: ed.year,
            shifts: ids.map(function (id) {
                var st = ed.state[id], m = meta(id);
                var p = st.std.params;
                return {
                    id: id, rowVersion: m.rowVersion, startMinute: p.start, lessonMinutes: p.lesson, breakMinutes: p.brk, lessonCount: p.count,
                    specialBreaks: Object.keys(p.specials).map(function (k) { return { afterLessonNo: +k, durationMinutes: p.specials[k], name: st.names[k] || null }; }),
                    programs: [{ day: null, slots: slotsOut(st.std) }].concat(Object.keys(st.days).map(function (d) { return { day: +d, slots: slotsOut(st.days[d]) }; }))
                };
            })
        };
        ed.saving = true;
        renderToolbar();
        postJson(ed.saveUrl, ed.token, body).then(function (data) {
            ed.saving = false;
            if (data.ok) {
                ed.initial = {};
                ed.meta.forEach(function (m) { ed.initial[m.id] = JSON.stringify(ed.state[m.id]); });
                changed(data.message);
                return;
            }
            ed.problems = data.problems || [];
            box.innerHTML = '';
            var title = document.createElement('div');
            title.textContent = data.error || L('saveError');
            box.appendChild(title);
            if (ed.problems.length) {
                var list = document.createElement('ul');
                list.className = 'mb-0';
                ed.problems.forEach(function (p) {
                    var m = meta(p.shiftId);
                    var item = document.createElement('li');
                    item.textContent = (m ? m.code : '') + (p.day ? ' · ' + dayName(p.day) : '') + ': ' + p.message;
                    list.appendChild(item);
                });
                box.appendChild(list);
            }
            box.hidden = false;
            renderAll();
        }).catch(function () {
            ed.saving = false;
            box.textContent = L('saveError');
            box.hidden = false;
            renderToolbar();
        });
    }

    // ---- editor events -----------------------------------------------------------------------------

    function readInt(input, min, max) {
        var v = parseInt(input.value, 10);
        return isNaN(v) ? null : Math.max(min, Math.min(max, v));
    }

    function onEditorChange(t) {
        var id = ed.selected;
        var prog = program(id, ed.day);
        var names = ed.day ? null : ed.state[id].names;
        if (t.matches('[data-sh-recalc]')) { ed.recalc = t.checked; return; }
        if (t.matches('[data-sh-custom-from]')) {
            if (t.value === '') return;
            var from = +t.value;
            commit(function () { ed.state[id].days[ed.day] = cloneProgram(from ? ed.state[id].days[from] : ed.state[id].std); });
            return;
        }
        if (t.matches('[data-sh-copy-from]')) {
            if (t.value === '') return;
            var source = +t.value;
            commit(function () { ed.state[id].days[ed.day] = cloneProgram(source ? ed.state[id].days[source] : ed.state[id].std); });
            return;
        }
        if (!prog) return;
        if (t.matches('[data-sh-p]')) {
            var key = t.getAttribute('data-sh-p');
            var value = key === 'start' ? E.parse(t.value) : key === 'count' ? readInt(t, 1, E.MAX_LESSONS) : key === 'lesson' ? readInt(t, 1, 180) : readInt(t, 0, 180);
            if (value === null) { renderPanel(); return; }
            commit(function () {
                if (key === 'count') setCount(prog, value, names);
                else if (key === 'start') {
                    // The start moves the program; fixed slots stay where they are.
                    prog.params.start = value;
                } else prog.params[key] = value;
            });
            return;
        }
        if (t.matches('[data-sh-sp]')) {
            var span = t.closest('[data-after]');
            var after = +span.getAttribute('data-after');
            var what = t.getAttribute('data-sh-sp');
            commit(function () {
                if (what === 'name') {
                    if (t.value.trim()) names[after] = t.value.trim(); else delete names[after];
                } else if (what === 'duration') {
                    var d = readInt(t, 0, 180);
                    if (d !== null) prog.params.specials[after] = d;
                } else {
                    var to = readInt(t, 1, prog.params.count - 1);
                    if (to === null || to === after || Object.prototype.hasOwnProperty.call(prog.params.specials, to)) return;
                    prog.params.specials[to] = prog.params.specials[after];
                    delete prog.params.specials[after];
                    if (names && names[after]) { names[to] = names[after]; delete names[after]; }
                }
            });
            return;
        }
        if (t.matches('[data-sh-t]')) {
            var n = +t.closest('tr').getAttribute('data-n');
            var c = compute(prog);
            var slot = c.slots[n - 1];
            var kind = t.getAttribute('data-sh-t');
            if (kind === 'b') {
                var gap = readInt(t, 0, 180);
                if (gap === null) { renderPanel(); return; }
                commit(function () { setBreak(prog, n, gap, ed.recalc, names); });
                return;
            }
            var minute = E.parse(t.value);
            if (minute === null) { renderPanel(); return; }
            var s = kind === 's' ? minute : slot.s, e = kind === 'e' ? minute : slot.e;
            // Changing the start keeps the duration when the following slots are recalculated.
            if (kind === 's' && ed.recalc) e = minute + (slot.e - slot.s);
            commit(function () { setLesson(prog, n, s, e, ed.recalc); });
        }
    }

    function onEditorClick(event) {
        var t = event.target;
        if (t.closest('[data-pop-close]')) { closePopover(); return; }
        if (t.closest('[data-pop-apply]')) { applyPopover(t.closest('.sh-pop')); return; }
        if (t.closest('[data-pop-revert]')) {
            var pop = t.closest('.sh-pop');
            var pn = +pop.dataset.n;
            closePopover();
            commit(function () { delete program(ed.selected, ed.day).anchors[pn]; });
            return;
        }
        if (!t.closest('.sh-pop')) closePopover();

        var dayButton = t.closest('[data-sh-days] [data-day]');
        if (dayButton) {
            ed.day = +dayButton.getAttribute('data-day');
            renderAll();
            return;
        }
        var zoom = t.closest('[data-sh-zoom]');
        if (zoom) {
            var how = zoom.getAttribute('data-sh-zoom');
            if (how === 'fit') fit(0.3); else zoomBy(how === 'in' ? 1 : -1);
            return;
        }
        if (t.closest('[data-sh-undo]')) { undo(); return; }
        if (t.closest('[data-sh-redo]')) { redo(); return; }
        if (t.closest('[data-sh-save]')) { save(); return; }
        if (t.closest('[data-sh-discard]')) {
            if (!window.confirm(L('confirmDiscard'))) return;
            ed.undo.push(snapshot());
            ed.redo = [];
            var all = {};
            ed.meta.forEach(function (m) { all[m.id] = JSON.parse(ed.initial[m.id]); });
            ed.state = all;
            ed.problems = null;
            ed.node.querySelector('[data-sh-errors]').hidden = true;
            renderAll();
            return;
        }
        var id = ed.selected;
        var prog = program(id, ed.day);
        var names = ed.day ? null : ed.state[id].names;
        if (t.closest('[data-sh-auto]')) {
            if (!prog || !window.confirm(L('confirmAuto'))) return;
            commit(function () { prog.anchors = {}; });
            return;
        }
        if (t.closest('[data-sh-custom-on]')) {
            commit(function () { ed.state[id].days[ed.day] = cloneProgram(ed.state[id].std); });
            return;
        }
        if (t.closest('[data-sh-custom-off]')) {
            if (!window.confirm(format(L('confirmBackToStandard'), [dayName(ed.day)]))) return;
            commit(function () { delete ed.state[id].days[ed.day]; });
            return;
        }
        if (t.closest('[data-sh-apply]')) {
            var targets = Array.prototype.map.call(ed.node.querySelectorAll('[data-sh-apply-day]:checked'), function (b) { return +b.getAttribute('data-sh-apply-day'); });
            if (!targets.length || !prog) return;
            commit(function () { targets.forEach(function (d) { ed.state[id].days[d] = cloneProgram(prog); }); });
            return;
        }
        if (t.closest('[data-sh-sp-add]') && prog) {
            var free = 0;
            for (var k = 1; k < prog.params.count; k++) if (!Object.prototype.hasOwnProperty.call(prog.params.specials, k)) { free = k; break; }
            if (free) commit(function () { prog.params.specials[free] = prog.params.brk + 10; });
            return;
        }
        if (t.closest('[data-sh-sp-remove]') && prog) {
            var after = +t.closest('[data-after]').getAttribute('data-after');
            commit(function () { delete prog.params.specials[after]; if (names) delete names[after]; });
            return;
        }
        if (t.closest('[data-sh-revert]') && prog) {
            var rn = +t.closest('tr').getAttribute('data-n');
            commit(function () { delete prog.anchors[rn]; });
            return;
        }
        if (t.closest('[data-sh-add-lesson]') && prog) {
            commit(function () { setCount(prog, Math.min(E.MAX_LESSONS, prog.params.count + 1), names); });
            return;
        }
        if (t.closest('[data-sh-remove-lesson]') && prog) {
            commit(function () { setCount(prog, Math.max(1, prog.params.count - 1), names); });
            return;
        }
        // Timeline: a row selects its shift; a segment of the selected row opens its popover.
        var row = t.closest('.sh-tl__row');
        if (row) {
            var rowId = +row.getAttribute('data-shift');
            if (rowId !== ed.selected) {
                ed.selected = rowId;
                ed.problems = ed.problems;
                renderAll();
                return;
            }
            var seg = t.closest('.sh-seg');
            if (seg && ed.canEdit && program(rowId, ed.day) && !t.closest('[data-sh-resize]')) openPopover(seg);
        }
    }

    function undo() {
        if (!ed.undo.length) return;
        ed.redo.push(snapshot());
        restore(ed.undo.pop());
    }

    function redo() {
        if (!ed.redo.length) return;
        ed.undo.push(snapshot());
        restore(ed.redo.pop());
    }

    document.addEventListener('pointerdown', function (event) {
        if (!ed || !ed.node.contains(event.target) || event.button !== 0) return;
        var row = event.target.closest('.sh-tl__row.is-selected');
        if (!row) return;
        if (event.target.closest('[data-sh-move]')) { startDrag(event, 'move', null); return; }
        var handle = event.target.closest('[data-sh-resize]');
        if (handle) startDrag(event, 'resize', handle.closest('.sh-seg'));
    });
    document.addEventListener('pointermove', function (event) { if (drag) moveDrag(event); });
    document.addEventListener('pointerup', function (event) { if (drag) endDrag(event); });
    document.addEventListener('pointercancel', function () {
        if (!drag) return;
        ed.state = JSON.parse(drag.base);
        drag = null;
        document.body.classList.remove('sh-dragging');
        renderAll();
    });

    document.addEventListener('keydown', function (event) {
        if (!ed || !document.body.contains(ed.node)) return;
        if (event.key === 'Escape') closePopover();
        var pop = event.target.closest && event.target.closest('.sh-pop');
        if (pop && event.key === 'Enter') { event.preventDefault(); applyPopover(pop); return; }
        var seg = event.target.closest && event.target.closest('.sh-tl__row.is-selected .sh-seg[tabindex]');
        if (seg && (event.key === 'Enter' || event.key === ' ')) { event.preventDefault(); openPopover(seg); return; }
        if (!ed.canEdit || !(event.ctrlKey || event.metaKey)) return;
        if (event.target.matches && event.target.matches('input, textarea, select')) return;
        var key = event.key.toLowerCase();
        if (key === 'z' && !event.shiftKey) { event.preventDefault(); undo(); }
        else if (key === 'y' || (key === 'z' && event.shiftKey)) { event.preventDefault(); redo(); }
    });

    if (root) {
        root.addEventListener('click', function (event) {
            if (ed && ed.node.contains(event.target)) onEditorClick(event);
        });
        root.addEventListener('change', function (event) {
            if (ed && ed.node.contains(event.target) && !event.target.closest('.sh-pop')) onEditorChange(event.target);
        });
        root.addEventListener('input', function (event) {
            var pop = event.target.closest('.sh-pop');
            if (!pop || pop.dataset.kind !== 'lesson') return;
            var s = E.parse(pop.querySelector('[data-pop="s"]').value), e = E.parse(pop.querySelector('[data-pop="e"]').value);
            pop.querySelector('[data-pop-duration]').textContent = s !== null && e !== null ? e - s : '—';
        });
        window.addEventListener('resize', function () { if (ed && document.body.contains(ed.node)) renderTimeline(); });
    }

    // ==========================================================================================
    // Default shift of the levels
    // ==========================================================================================

    var levelsDirty = {};

    function levelsNode() { return root && root.querySelector('[data-sh-levels]'); }

    function levelValue(tr) {
        var checked = tr.querySelector('input[type=radio]:checked');
        return checked ? checked.value : '';
    }

    function refreshLevels(node) {
        levelsDirty = {};
        var missing = 0;
        node.querySelectorAll('tr[data-row]').forEach(function (tr) {
            var value = levelValue(tr);
            if (value !== (tr.getAttribute('data-initial') || '')) levelsDirty[tr.getAttribute('data-row')] = value;
            tr.classList.toggle('is-changed', levelsDirty.hasOwnProperty(tr.getAttribute('data-row')));
            tr.classList.toggle('is-missing', value === '');
            var warn = tr.querySelector('[data-sh-warn]');
            if (warn) warn.hidden = value !== '';
            if (value === '') missing++;
        });
        var count = Object.keys(levelsDirty).length;
        var box = node.querySelector('[data-sh-levels-dirty]');
        if (box) {
            box.hidden = count === 0;
            node.querySelector('[data-sh-levels-dirty-count]').textContent = count;
        }
        node.querySelectorAll('[data-sh-levels-save], [data-sh-levels-discard]').forEach(function (b) { b.disabled = count === 0; });
        var badge = node.querySelector('[data-sh-missing]');
        badge.textContent = format(node.getAttribute('data-l-missing'), [missing]);
        badge.classList.toggle('sh-levels__missing', missing > 0);
    }

    if (root) {
        root.addEventListener('change', function (event) {
            var node = levelsNode();
            if (node && node.contains(event.target) && event.target.matches('input[type=radio]')) refreshLevels(node);
        });
        root.addEventListener('click', function (event) {
            var node = levelsNode();
            if (!node || !node.contains(event.target)) return;
            var apply = event.target.closest('[data-sh-apply-cycle]');
            if (apply) {
                var shift = apply.getAttribute('data-shift');
                node.querySelectorAll('tbody[data-sh-cycle="' + apply.getAttribute('data-sh-apply-cycle') + '"] tr[data-row]').forEach(function (tr) {
                    var radio = tr.querySelector('input[type=radio][value="' + shift + '"]');
                    if (radio && !radio.disabled) radio.checked = true;
                });
                refreshLevels(node);
                return;
            }
            if (event.target.closest('[data-sh-levels-discard]')) {
                node.querySelectorAll('tr[data-row]').forEach(function (tr) {
                    var radio = tr.querySelector('input[type=radio][value="' + (tr.getAttribute('data-initial') || '') + '"]');
                    if (radio) radio.checked = true;
                });
                refreshLevels(node);
                return;
            }
            if (event.target.closest('[data-sh-levels-save]')) {
                var rows = Object.keys(levelsDirty).map(function (key) { return { gradeLevelId: +key, shiftId: levelsDirty[key] === '' ? null : +levelsDirty[key] }; });
                var token = node.querySelector('input[name="__RequestVerificationToken"]').value;
                var errors = node.querySelector('[data-sh-levels-errors]');
                postJson(node.getAttribute('data-save'), token, { schoolYearId: +node.getAttribute('data-year'), rows: rows, updateInheritedClasses: !node.querySelector('[data-sh-levels-classes]') || node.querySelector('[data-sh-levels-classes]').checked }).then(function (data) {
                    if (data.ok) {
                        levelsDirty = {};
                        changed(data.message);
                        return;
                    }
                    errors.textContent = data.error || node.getAttribute('data-l-saved-error');
                    errors.hidden = false;
                }).catch(function () {
                    errors.textContent = node.getAttribute('data-l-saved-error');
                    errors.hidden = false;
                });
            }
        });
    }

    // ==========================================================================================
    // Content changes, leaving with unsaved changes, year picker
    // ==========================================================================================

    function setup() {
        var node = editorNode();
        if (node && (!ed || ed.node !== node)) initEditor(node);
        if (!node) ed = null;
        if (!levelsNode()) levelsDirty = {};
    }

    function anyDirty() { return isDirty() || Object.keys(levelsDirty).length > 0; }

    function leaveText() {
        var levels = levelsNode();
        return ed ? L('leave') : levels ? levels.getAttribute('data-l-leave') : '';
    }

    if (root) {
        setup();
        new MutationObserver(setup).observe(root, { childList: true });
        document.addEventListener('click', function (event) {
            if (!anyDirty()) return;
            var link = event.target.closest('[data-pt-live-tab], [data-pt-live-reset], a[href]:not([href^="#"])');
            if (!link || (ed && ed.node.contains(link))) return;
            if (!window.confirm(leaveText())) {
                event.preventDefault();
                event.stopImmediatePropagation();
                return;
            }
            if (ed) ed.initial = JSON.parse(JSON.stringify(ed.meta.reduce(function (acc, m) { acc[m.id] = JSON.stringify(ed.state[m.id]); return acc; }, {})));
            levelsDirty = {};
        }, true);
        window.addEventListener('beforeunload', function (event) {
            if (!anyDirty()) return;
            event.preventDefault();
            event.returnValue = '';
        });
    }

    document.addEventListener('change', function (event) {
        var select = event.target.closest('[data-sh-yearpicker] select[name="year"]');
        if (!select) return;
        if (anyDirty() && !window.confirm(leaveText())) {
            select.value = new URL(window.location.href).searchParams.get('year') || select.querySelector('option[selected]').value;
            return;
        }
        if (ed) ed.initial = ed.meta.reduce(function (acc, m) { acc[m.id] = JSON.stringify(ed.state[m.id]); return acc; }, {});
        levelsDirty = {};
        var url = new URL(window.location.href);
        url.searchParams.set('year', select.value);
        url.searchParams.delete('shift');
        window.location.assign(url.toString());
    });

    // ==========================================================================================
    // Dialogs
    // ==========================================================================================

    var modal = document.getElementById('ptModal');
    if (!modal) return;

    function shiftForm() { return modal.querySelector('form[data-sh-form]'); }

    function formParams(form) {
        var value = function (name) { return form.querySelector('[data-sh-param="' + name + '"]').value; };
        var start = E.parse(value('start'));
        var lesson = parseInt(value('lesson'), 10), brk = parseInt(value('brk'), 10), count = parseInt(value('count'), 10);
        if (start === null || isNaN(lesson) || isNaN(brk) || isNaN(count) || lesson < 1 || lesson > 180 || brk < 0 || brk > 180 || count < 1 || count > 14) return null;
        var specials = {};
        var ok = true;
        form.querySelectorAll('[data-sh-break]').forEach(function (row) {
            var after = parseInt(row.querySelector('[data-sh-break-after]').value, 10);
            var d = parseInt(row.querySelector('[data-sh-break-duration]').value, 10);
            if (isNaN(after) && isNaN(d)) return;
            if (isNaN(after) || isNaN(d) || after < 1 || after >= count || d < 0 || d > 180 || specials.hasOwnProperty(after)) { ok = false; return; }
            specials[after] = d;
        });
        return ok ? { start: start, lesson: lesson, brk: brk, count: count, specials: specials } : null;
    }

    function renumberBreaks(form) {
        form.querySelectorAll('[data-sh-break]').forEach(function (row, i) {
            row.querySelectorAll('input').forEach(function (input) {
                var field = input.getAttribute('data-field') || (input.name.match(/\]\.(\w+)$/) || [])[1];
                if (!field) return;
                input.setAttribute('data-field', field);
                input.name = 'Input.SpecialBreaks[' + i + '].' + field;
            });
        });
    }

    function renderFormPreview(form) {
        var body = form.querySelector('[data-sh-preview]');
        var problems = form.querySelector('[data-sh-preview-problems]');
        var bar = form.querySelector('[data-sh-preview-bar]');
        var p = formParams(form);
        var setTotal = function (key, text) { form.querySelector('[data-total="' + key + '"]').textContent = text; };
        if (!p) {
            body.innerHTML = '<tr><td colspan="4" class="text-muted">' + esc(form.getAttribute('data-l-invalid')) + '</td></tr>';
            bar.innerHTML = '';
            problems.hidden = true;
            ['lessons', 'breaks', 'span', 'end'].forEach(function (k) { setTotal(k, '—'); });
            return;
        }
        var reference = JSON.parse(form.querySelector('[data-sh-reference]').textContent);
        var current = reference ? toSlots(reference.programs['0']) : [];
        var keep = !form.querySelector('[data-sh-mode][value="Full"]') || !form.querySelector('[data-sh-mode][value="Full"]').checked;
        var fixed = reference && keep ? E.fixedPoints(paramsOf(reference), current) : {};
        var result = E.generate(p, fixed);
        var isEdit = !!form.querySelector('[data-sh-mode]');
        var html = [];
        var count = Math.max(result.slots.length, isEdit ? current.length : 0);
        for (var n = 1; n <= count; n++) {
            var s = result.slots[n - 1], c = isEdit ? current[n - 1] : null;
            var next = result.slots[n];
            var status = '', cls = '';
            if (!s) { status = form.getAttribute('data-l-removed'); cls = 'sh-diff--removed'; }
            else if (isEdit && !c) { status = form.getAttribute('data-l-new'); cls = 'sh-diff--changed'; }
            else if (isEdit && (c.s !== s.s || c.e !== s.e)) { status = form.getAttribute('data-l-changed') + ' (' + range(c.s, c.e) + ')'; cls = 'sh-diff--changed'; }
            if (s && s.m) status = (status ? status + ' · ' : '') + form.getAttribute('data-l-manual');
            var special = s && next && p.specials.hasOwnProperty(n);
            html.push('<tr class="' + cls + '"><td>' + n + '</td><td>' + (s ? range(s.s, s.e) : (c ? '<s>' + range(c.s, c.e) + '</s>' : '')) + '</td>' +
                '<td' + (special ? ' class="sh-table__special"' : '') + '>' + (s && next ? (next.s - s.e) + ' min' : '—') + '</td><td class="small text-muted">' + esc(status) + '</td></tr>');
        }
        body.innerHTML = html.join('');
        var messages = result.conflicts.map(function (c) {
            if (c.kind === 'midnight') return form.getAttribute('data-l-midnight');
            return c.manual
                ? format(form.getAttribute('data-l-conflict2'), [c.on, range(c.os, c.oe), c.n, E.fmt(c.s)])
                : format(form.getAttribute('data-l-conflict'), [c.n, E.fmt(c.s), c.on, range(c.os, c.oe)]);
        });
        problems.innerHTML = messages.map(function (m) { return '<div>' + esc(m) + '</div>'; }).join('');
        problems.hidden = messages.length === 0;
        // Proportional bar
        var t = E.totals(result.slots);
        var color = form.querySelector('[data-sh-param="color"]').value || '#DCE8FB';
        var parts = ['<div class="sh-mini" style="--sh-color:' + esc(color) + '">'];
        result.slots.forEach(function (s, i) {
            parts.push('<span class="sh-mini__lesson' + (s.m ? ' is-manual' : '') + '" style="flex:' + Math.max(1, s.e - s.s) + '" title="' + range(s.s, s.e) + '">' + s.n + '</span>');
            var next = result.slots[i + 1];
            if (next && next.s > s.e) parts.push('<span class="sh-mini__break' + (p.specials.hasOwnProperty(s.n) ? ' is-special' : '') + '" style="flex:' + (next.s - s.e) + '"></span>');
        });
        parts.push('</div>');
        bar.innerHTML = parts.join('');
        setTotal('lessons', duration(t.lessons));
        setTotal('breaks', duration(t.breaks));
        setTotal('span', duration(t.span));
        setTotal('end', t.end === null ? '—' : (t.end > E.LAST_MINUTE ? '> 23:59' : E.fmt(t.end)));
    }

    modal.addEventListener('input', function (event) {
        var form = shiftForm();
        if (form && form.contains(event.target)) renderFormPreview(form);
    });

    modal.addEventListener('click', function (event) {
        var form = shiftForm();
        if (!form) return;
        if (event.target.closest('[data-sh-break-add]')) {
            var template = form.querySelector('[data-sh-break-template]');
            var tbody = form.querySelector('[data-sh-breaks]');
            tbody.appendChild(template.content.cloneNode(true));
            renumberBreaks(form);
            var p = formParams(form);
            var rows = tbody.querySelectorAll('[data-sh-break]');
            var input = rows[rows.length - 1].querySelector('[data-sh-break-after]');
            input.focus();
            renderFormPreview(form);
            return;
        }
        var remove = event.target.closest('[data-sh-break-remove]');
        if (remove) {
            remove.closest('[data-sh-break]').remove();
            renumberBreaks(form);
            renderFormPreview(form);
        }
    });

    modal.addEventListener('change', function (event) {
        var t = event.target;
        var form = shiftForm();
        if (form && form.contains(t)) renderFormPreview(form);
        var regen = modal.querySelector('form[data-sh-regenerate]');
        if (regen && (t.matches('[data-sh-regen-mode]') || t.name === 'ResetCustomDays')) {
            var url = new URL(regen.getAttribute('data-preview'), window.location.href);
            url.searchParams.set('mode', regen.querySelector('[data-sh-regen-mode]:checked').value);
            var reset = regen.querySelector('[name="ResetCustomDays"]');
            if (reset && reset.checked) url.searchParams.set('reset', 'true');
            if (t.matches('[data-sh-regen-mode]')) window.ptModal.open(url.toString());
        }
        var copy = modal.querySelector('form[data-sh-copy]');
        if (copy) {
            if (t.matches('[data-sh-copy-source]')) {
                var src = new URL(copy.getAttribute('data-preview'), window.location.href);
                src.searchParams.set('source', t.value);
                window.ptModal.open(src.toString());
            }
            if (t.matches('[data-sh-overwrite]')) {
                var confirmBox = copy.querySelector('[data-sh-confirm]');
                confirmBox.hidden = !t.checked;
                if (!t.checked) confirmBox.querySelector('input').checked = false;
            }
        }
    });

    new MutationObserver(function () {
        var dialog = modal.querySelector('.modal-dialog');
        dialog.classList.toggle('modal-xl', !!modal.querySelector('[data-pt-wide]'));
        var form = shiftForm();
        if (form && !form.dataset.ready) {
            form.dataset.ready = 'true';
            renderFormPreview(form);
        }
    }).observe(modal.querySelector('.modal-content'), { childList: true });
})();
