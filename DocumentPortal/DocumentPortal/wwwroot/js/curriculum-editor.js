// ---------------------------------------------------------------------------
// Matrix editor of the curriculum templates (stage 4.1.2). Opened by any
// element with data-cu-editor="<EditorData URL>" in a large dialog over the
// page. Same editor for every template: editable for a draft the user may
// change, read only otherwise. The calculations, the selection operations,
// undo/redo and the changes to save are in curriculum-editor-core.js; this
// file draws the matrix and handles the mouse, the keyboard and the server:
//  - the changes stay in the page until "Save", which sends only what changed
//    (with the row version of the template: a concurrent change is refused);
//  - the totals are recalculated in the page, without requests;
//  - the check of the plan runs on the server, on the content shown.
// No library besides Bootstrap's styles and icons.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var core = window.CuEditorCore;
    if (!core) return;

    // BUG: a budget of hours of the plan (e.g. flexible CS, the CDEOȘ range), distributed by the school; not a subject.
    var POSITIONS = ['LM1', 'LM2', 'OPT', 'OPTI', 'BUG'];
    var POSITION_NAMES = {
        LM1: 'Modern language 1', LM2: 'Modern language 2', OPT: 'Optional subject', OPTI: 'Integrated optional', POS: 'Position of the plan',
        BUG: 'Budget of hours'
    };
    var MODE_KEY = 'cu-editor-mode';
    var current = null;

    function esc(s) {
        return String(s == null ? '' : s).replace(/[&<>"']/g, function (ch) {
            return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[ch];
        });
    }

    function unique(list) { return list.filter(function (x, i) { return list.indexOf(x) === i; }); }

    document.addEventListener('click', function (event) {
        var trigger = event.target.closest('[data-cu-editor]');
        if (!trigger) return;
        event.preventDefault();
        if (!current) current = createEditor(trigger.getAttribute('data-cu-editor'), trigger);
    });

    function createEditor(dataUrl, opener) {
        var texts = {}, sep = ',', token = '', urls = {};
        var view = null, saved = null, doc = null;
        var undo = new core.History(200);
        var readOnly = true, isGlobal = true, busy = false;
        var mode = null;
        try { mode = window.localStorage.getItem(MODE_KEY); } catch (e) { mode = null; }
        var collapsedGrades = {}, collapsedAreas = {}, expanded = {};
        var search = '';
        var cols = [], vis = [], cellEls = [];
        var sel = null;            // { ar, ac, r, c }: anchor and active cell (indices of vis / cols)
        var editing = null;        // { td, input, target, typed }
        var issues = [], issueMap = {}, counts = null, checkTimer = null, checkSeq = 0;
        var changedOutside = false, movedTo = null;
        var clip = null, dragging = null, selecting = false;
        var byId = { comp: {}, area: {}, subject: {}, standard: {}, activity: {} };

        var overlay = document.createElement('div');
        overlay.className = 'cu-ed-overlay';
        overlay.innerHTML = '<div class="cu-ed" role="dialog" aria-modal="true" aria-labelledby="cu-ed-title" tabindex="-1">' +
            '<div class="cu-ed-loading"><span class="spinner-border spinner-border-sm" aria-hidden="true"></span></div></div>';
        document.body.appendChild(overlay);
        document.body.classList.add('cu-ed-open');
        var root = overlay.firstChild;
        root.focus();
        var grid, table, panel, foot, pop, modal, live, toastBox;

        function T(key) { return texts[key] || key; }
        function F(key) {
            var args = Array.prototype.slice.call(arguments, 1);
            return T(key).replace(/\{(\d+)\}/g, function (m, i) { return args[i] != null ? args[i] : ''; });
        }
        function H(v) { return core.hours(v, sep); }
        function yr() { return T('yr (per year)'); }
        function gradeName(g) { return (view.gradeNames && view.gradeNames[g]) || String(g); }
        function compCode(id) { return id === 0 ? '—' : byId.comp[id] ? byId.comp[id].code : '#' + id; }
        function compName(id) { return id === 0 ? T('Without component') : byId.comp[id] ? byId.comp[id].name : '#' + id; }
        function areaName(id) { return id == null ? T('Without curricular area') : byId.area[id] ? byId.area[id].name : '#' + id; }
        function areaKey(a) { return a == null ? 'none' : String(a); }

        // ------------------------------------------------------------ server

        function request(url, body) {
            return fetch(url, {
                method: body === undefined ? 'GET' : 'POST', credentials: 'same-origin',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token, 'X-Requested-With': 'XMLHttpRequest' },
                body: body === undefined ? undefined : JSON.stringify(body)
            }).then(function (r) {
                return r.text().then(function (text) {
                    var data = {};
                    try { data = text ? JSON.parse(text) : {}; } catch (e) { data = {}; }
                    if (!r.ok && !data.error) data.error = r.status === 403 ? T('You do not have the right to do this.')
                        : r.status === 404 ? T('The template no longer exists.') : T('The operation is not possible.');
                    return { ok: r.ok, status: r.status, data: data };
                });
            }, function () {
                return { ok: false, status: 0, data: { error: T('The server cannot be reached. Check the connection and try again.') } };
            });
        }

        function load(url, keepView) {
            return request(url).then(function (res) {
                if (!res.ok) {
                    if (!view) { window.alert(res.data.error || 'Error'); destroy(); return; }
                    showError(res.data.error);
                    return;
                }
                init(res.data, keepView);
            });
        }
        load(dataUrl, false);

        // ------------------------------------------------------------ setup

        function init(data, keepView) {
            texts = data.texts || {};
            sep = data.decimalSeparator || ',';
            token = data.token || token;
            urls = data.urls;
            view = data.view;
            saved = view.document;
            doc = core.clone(saved);
            undo.clear();
            readOnly = !view.canEdit;
            isGlobal = view.info.isGlobal;
            byId = { comp: {}, area: {}, subject: {}, standard: {}, activity: {} };
            view.components.forEach(function (c) { byId.comp[c.id] = c; });
            view.areas.forEach(function (a) { byId.area[a.id] = a; });
            view.subjects.forEach(function (s) { byId.subject[s.id] = s; });
            view.standardSubjects.forEach(function (s) { byId.standard[s.id] = s; });
            view.activityTypes.forEach(function (a) { byId.activity[a.id] = a; });
            if (mode !== 'compact' && mode !== 'detailed') mode = doc.components.length > 1 ? 'detailed' : 'compact';
            if (!keepView) { sel = null; collapsedGrades = {}; collapsedAreas = {}; expanded = {}; search = ''; }
            issues = []; issueMap = {}; counts = null;
            skeleton();
            render();
            if (!sel) selectFirst();
            grid.focus({ preventScroll: true });
            runCheck();
        }

        function skeleton() {
            var info = view.info;
            var status = info.status === 1 ? T('Draft') : info.status === 2 ? T('Published') : T('Archived');
            var statusCss = info.status === 1 ? 'cu-status--draft' : info.status === 2 ? 'cu-status--published' : 'cu-status--archived';
            var facts = [info.cycleName, info.specializationName, info.profileName, info.regimeName].filter(Boolean).map(esc).join(' · ');
            var edit = !readOnly;
            var b = function (attr, icon, label, extra) {
                return '<button type="button" class="btn btn-sm btn-light" ' + attr + ' title="' + esc(label) + '"' + (extra || '') + '><i class="bi ' + icon + '" aria-hidden="true"></i><span class="cu-ed-tl">' + esc(label) + '</span></button>';
            };
            var ib = function (attr, icon, label, keys) {
                return '<button type="button" class="btn btn-sm btn-light cu-ed-icon" ' + attr + ' title="' + esc(label + (keys ? ' (' + keys + ')' : '')) + '" aria-label="' + esc(label) + '"><i class="bi ' + icon + '" aria-hidden="true"></i></button>';
            };
            root.innerHTML =
                '<header class="cu-ed-head">' +
                '  <div class="cu-ed-head__main">' +
                '    <h2 class="cu-ed-title" id="cu-ed-title">' + esc(info.name) + '</h2>' +
                '    <div class="cu-ed-badges">' +
                '      <span class="cu-status ' + statusCss + '">' + esc(status) + '</span>' +
                '      <span class="pt-tag">' + esc(info.code) + ' · v' + info.versionNumber + '</span>' +
                '      <span class="badge text-bg-light">' + esc(info.isGlobal ? T('Global template') : T('Template of the institution')) + '</span>' +
                (info.isOfficial ? '<span class="badge cu-official"><i class="bi bi-patch-check" aria-hidden="true"></i> ' + esc(T('Official')) + '</span>' : '') +
                (readOnly ? '<span class="badge text-bg-secondary"><i class="bi bi-lock" aria-hidden="true"></i> ' + esc(T('Read only')) + '</span>' : '') +
                '      <span class="cu-ed-facts">' + facts + '</span>' +
                '    </div>' +
                '  </div>' +
                '  <div class="cu-ed-head__tools">' +
                ib('data-act="help"', 'bi-keyboard', T('Keyboard shortcuts')) +
                ib('data-act="max"', 'bi-arrows-fullscreen', T('Maximize / restore')) +
                ib('data-act="close"', 'bi-x-lg', T('Close')) +
                '  </div>' +
                '</header>' +
                '<div class="cu-ed-toolbar" role="toolbar" aria-label="' + esc(T('Editor tools')) + '">' +
                (edit ? '<div class="cu-ed-group">' +
                    b('data-act="add-subject"', 'bi-plus-lg', T('Add subject')) +
                    b('data-act="add-area"', 'bi-collection', T('Add curricular area')) +
                    b('data-act="grades"', 'bi-123', T('Configure grades')) +
                    b('data-act="components"', 'bi-layout-three-columns', T('Configure components')) + '</div>' : '') +
                '<div class="btn-group btn-group-sm cu-ed-group" role="group" aria-label="' + esc(T('Display')) + '">' +
                '  <button type="button" class="btn btn-light" data-act="mode" data-mode="compact" title="' + esc(T('Compact: one total per grade')) + '">' + esc(T('Compact')) + '</button>' +
                '  <button type="button" class="btn btn-light" data-act="mode" data-mode="detailed" title="' + esc(T('Detailed: one column per component')) + '">' + esc(T('Detailed')) + '</button>' +
                '</div>' +
                '<div class="cu-ed-group">' +
                ib('data-act="expand"', 'bi-arrows-expand', T('Expand all')) +
                ib('data-act="collapse"', 'bi-arrows-collapse', T('Collapse all')) + '</div>' +
                (edit ? '<div class="cu-ed-group">' +
                    ib('data-act="undo"', 'bi-arrow-counterclockwise', T('Undo'), 'Ctrl+Z') +
                    ib('data-act="redo"', 'bi-arrow-clockwise', T('Redo'), 'Ctrl+Y') +
                    ib('data-act="fill-right"', 'bi-arrow-bar-right', T('Fill right'), 'Ctrl+R') +
                    ib('data-act="fill-down"', 'bi-arrow-bar-down', T('Fill down'), 'Ctrl+D') +
                    ib('data-act="apply-all"', 'bi-grid-3x3-gap', T('Same value in the whole selection'), 'Ctrl+Enter') +
                    ib('data-act="clear"', 'bi-eraser', T('Clear the selection'), 'Delete') + '</div>' : '') +
                '<label class="cu-ed-search"><i class="bi bi-search" aria-hidden="true"></i><span class="visually-hidden">' + esc(T('Search subject')) + '</span>' +
                '  <input type="search" class="form-control form-control-sm" data-search placeholder="' + esc(T('Search subject')) + '" autocomplete="off"></label>' +
                '<button type="button" class="btn btn-sm btn-outline-primary ms-auto" data-act="check"><i class="bi bi-clipboard-check" aria-hidden="true"></i> ' + esc(T('Check the plan')) + '</button>' +
                '</div>' +
                '<div class="cu-ed-body">' +
                '  <div class="cu-ed-scroll" tabindex="0" role="region" aria-label="' + esc(T('Matrix of the plan')) + '">' +
                '    <table class="cu-ed-grid" role="grid" aria-readonly="' + readOnly + '"></table>' +
                '  </div>' +
                '  <aside class="cu-ed-issues" hidden aria-labelledby="cu-ed-issues-title"></aside>' +
                '</div>' +
                '<footer class="cu-ed-foot"></footer>' +
                '<div class="cu-ed-pop" hidden></div>' +
                '<div class="cu-ed-modal" hidden></div>' +
                '<div class="cu-ed-toasts" aria-hidden="true"></div>' +
                '<div class="visually-hidden" role="status" aria-live="polite" data-live></div>';
            grid = root.querySelector('.cu-ed-scroll');
            table = root.querySelector('.cu-ed-grid');
            panel = root.querySelector('.cu-ed-issues');
            foot = root.querySelector('.cu-ed-foot');
            pop = root.querySelector('.cu-ed-pop');
            modal = root.querySelector('.cu-ed-modal');
            live = root.querySelector('[data-live]');
            toastBox = root.querySelector('.cu-ed-toasts');
            root.querySelector('[data-search]').value = search;
            bindGrid();
        }

        // ------------------------------------------------------------ names

        function rowName(r) {
            if (r.label) return r.label;
            if (r.subjectId && byId.subject[r.subjectId]) return byId.subject[r.subjectId].name;
            if (r.standardSubjectId && byId.standard[r.standardSubjectId]) return byId.standard[r.standardSubjectId].name;
            if (r.positionCode) return T(POSITION_NAMES[r.positionCode] || r.positionCode);
            return '?';
        }
        function rowSubjectName(r) {
            if (r.subjectId && byId.subject[r.subjectId]) return byId.subject[r.subjectId].name;
            if (r.standardSubjectId && byId.standard[r.standardSubjectId]) return byId.standard[r.standardSubjectId].name;
            return null;
        }
        function rowCode(r) {
            if (r.subjectId && byId.subject[r.subjectId]) return byId.subject[r.subjectId].code;
            if (r.standardSubjectId && byId.standard[r.standardSubjectId]) return byId.standard[r.standardSubjectId].code;
            return r.positionCode || '';
        }
        function matches(r) {
            if (!search) return true;
            return core.fold(rowName(r) + ' ' + rowCode(r) + ' ' + (rowSubjectName(r) || '')).indexOf(core.fold(search)) >= 0;
        }
        function activityTypesOf(r) {
            var defined = (r.subjectId && view.subjectActivities[r.subjectId]) || [];
            var used = [];
            r.cells.forEach(function (c) { (c.activities || []).forEach(function (a) { used.push(a.activityTypeId); }); });
            var list = unique(defined.concat(used));
            if (!list.length) list = view.activityTypes.filter(function (a) { return a.isActive; }).map(function (a) { return a.id; });
            var order = view.activityTypes.map(function (a) { return a.id; });
            return list.sort(function (a, b) { return order.indexOf(a) - order.indexOf(b); });
        }

        // ------------------------------------------------------------ model of the grid

        function buildCols() {
            cols = [];
            doc.grades.forEach(function (g, gi) {
                if (mode === 'detailed' && !collapsedGrades[g]) {
                    doc.components.forEach(function (comp, i) { cols.push({ grade: g, comp: comp, kind: 'cell', gi: gi, first: i === 0 }); });
                    cols.push({ grade: g, kind: 'total', gi: gi, first: false });
                } else cols.push({ grade: g, kind: 'gtotal', gi: gi, first: true });
            });
        }

        function buildRows() {
            vis = [];
            core.areaSequence(doc).forEach(function (a) {
                var all = core.rowsOf(doc, a), rows = all.filter(matches);
                if (search && !rows.length) return;
                vis.push({ type: 'area', area: a, count: all.length });
                if (collapsedAreas[areaKey(a)] && !search) return;
                rows.forEach(function (r) {
                    vis.push({ type: 'row', row: r, key: r.key });
                    if (!isGlobal && expanded[r.key]) {
                        activityTypesOf(r).forEach(function (t) { vis.push({ type: 'act', row: r, key: r.key, activity: t }); });
                    }
                });
            });
        }

        function cellsOf(row, grade) { return row.cells.filter(function (c) { return c.grade === grade; }); }

        /** Component edited through the total of a grade (compact mode): only when the value comes from one component. */
        function compactComp(row, grade) {
            var inGrade = cellsOf(row, grade).map(function (c) { return c.componentId; });
            if (inGrade.length === 1) return inGrade[0];
            if (inGrade.length > 1) return null;
            var used = unique(row.cells.map(function (c) { return c.componentId; }));
            if (used.length === 1 && doc.components.indexOf(used[0]) >= 0) return used[0];
            if (!used.length && doc.components.length === 1) return doc.components[0];
            return null;
        }

        function isCellRow(r) { return vis[r] && (vis[r].type === 'row' || vis[r].type === 'act'); }

        /** What a cell of the grid edits ({ key, comp, grade[, activity] }), or null when it cannot be edited. */
        function target(r, c) {
            var v = vis[r], col = cols[c];
            if (readOnly || !col || !isCellRow(r)) return null;
            var comp = col.kind === 'cell' ? col.comp : col.kind === 'gtotal' ? compactComp(v.row, col.grade) : null;
            if (comp == null) return null;
            if (v.type === 'act') {
                var cell = core.findCell(v.row, comp, col.grade);
                if (!cell || cell.notApplicable || cell.kind !== core.FIXED || cell.weekly == null) return null;
                return { key: v.key, comp: comp, grade: col.grade, activity: v.activity };
            }
            return { key: v.key, comp: comp, grade: col.grade };
        }

        function totalText(cells) {
            if (!cells.length) return '';
            if (cells.every(function (c) { return c.notApplicable; })) return '—';
            var t = core.total([{ cells: cells }], function () { return true; });
            var parts = [];
            if (cells.some(function (c) { return core.weekly(c); })) parts.push(core.formatInterval(t.min, t.max, sep));
            if (t.annual) parts.push(t.annual + '/' + yr());
            return parts.join(' + ');
        }

        function activitySum(row, grade, comp, type) {
            var sum = null;
            cellsOf(row, grade).forEach(function (c) {
                if (comp != null && c.componentId !== comp) return;
                var v = core.activityValue(c, type);
                if (v != null) sum = core.round((sum || 0) + v);
            });
            return sum;
        }

        // ------------------------------------------------------------ drawing

        function render() {
            if (!table) return;
            buildCols();
            buildRows();
            var h = [], edit = !readOnly;
            // Header: grades, then components and the total of each grade.
            h.push('<thead><tr class="cu-ed-h1"><th scope="col" class="cu-ed-name cu-ed-corner" rowspan="2">' + esc(T('Subject')) +
                '<span class="cu-ed-corner__hint">' + esc(T('weekly hours (heading)')) + '</span></th>');
            doc.grades.forEach(function (g, gi) {
                var span = cols.filter(function (c) { return c.grade === g; }).length;
                var toggle = mode === 'detailed' && doc.components.length > 0
                    ? '<button type="button" class="cu-ed-mini" data-grade-toggle="' + g + '" title="' + esc(collapsedGrades[g] ? T('Show the components of the grade') : T('Show only the total of the grade')) + '" aria-expanded="' + !collapsedGrades[g] + '"><i class="bi ' + (collapsedGrades[g] ? 'bi-chevron-right' : 'bi-chevron-down') + '" aria-hidden="true"></i></button>'
                    : '';
                h.push('<th scope="colgroup" colspan="' + span + '" class="cu-ed-gh g' + (gi % 2) + ' is-first" data-grade-head="' + g + '">' + toggle + esc(T('Grade')) + ' ' + esc(gradeName(g)) + '</th>');
            });
            h.push('</tr><tr class="cu-ed-h2">');
            cols.forEach(function (col, c) {
                var cls = 'g' + (col.gi % 2) + (col.first ? ' is-first' : '') + (col.kind !== 'cell' ? ' is-total' : '');
                var text = col.kind === 'cell' ? compCode(col.comp) : col.kind === 'total' ? 'Σ' : T('Total');
                var title = col.kind === 'cell' ? compName(col.comp) : T('Total of the grade (calculated)');
                h.push('<th scope="col" class="' + cls + '" data-hc="' + c + '" title="' + esc(title) + '"><abbr title="' + esc(title) + '">' + esc(text) + '</abbr></th>');
            });
            h.push('</tr></thead><tbody>');

            vis.forEach(function (v, r) {
                if (v.type === 'area') h.push(areaRow(v, r, edit));
                else if (v.type === 'row') h.push(subjectRow(v, r, edit));
                else h.push(activityRow(v, r));
            });
            if (!vis.length) {
                h.push('<tr><td class="cu-ed-empty" colspan="' + (cols.length + 1) + '">' +
                    esc(search ? T('No subject matches the search.') : T('The plan has no subjects yet.')) +
                    (edit && !search ? ' <button type="button" class="btn btn-sm btn-primary ms-2" data-act="add-subject"><i class="bi bi-plus-lg" aria-hidden="true"></i> ' + esc(T('Add subject')) + '</button>' : '') +
                    '</td></tr>');
            }
            h.push('</tbody><tfoot>' + footRows(edit) + '</tfoot>');
            table.innerHTML = h.join('');

            cellEls = vis.map(function () { return []; });
            table.querySelectorAll('tbody td[data-c]').forEach(function (td) {
                cellEls[+td.getAttribute('data-r')][+td.getAttribute('data-c')] = td;
            });
            stick();
            if (sel) clampSelection();
            paintSelection();
            paintIssues();
            updateFooter();
            updateToolbar();
        }

        function cellClasses(col) {
            return 'g' + (col.gi % 2) + (col.first ? ' is-first' : '') + (col.kind !== 'cell' ? ' is-total' : '');
        }

        function noteTitle(cell) {
            var parts = [];
            if (cell.requirement) parts.push(cell.requirement === 2 ? T('Optional (cell)') : T('Mandatory (cell)'));
            if (cell.notes) parts.push(T('Notes') + ': ' + cell.notes);
            if (cell.methodNotes) parts.push(T('Methodological notes') + ': ' + cell.methodNotes);
            return parts.join('\n');
        }

        function subjectRow(v, r, edit) {
            var row = v.row, savedRow = row.key > 0 ? core.findRow(saved, row.key) : null;
            var h = ['<tr class="cu-ed-row' + (row.requirement === 2 ? ' is-optional' : '') + '" data-key="' + row.key + '" data-vr="' + r + '">'];
            var sub = rowSubjectName(row);
            var actCount = isGlobal ? 0 : row.cells.reduce(function (n, c) { return n + (c.activities || []).length; }, 0);
            h.push('<th scope="row" class="cu-ed-name" data-r="' + r + '"><div class="cu-ed-name__in">' +
                (edit ? '<span class="cu-ed-handle" draggable="true" data-drag-row="' + row.key + '" title="' + esc(T('Drag to move the subject')) + '"><i class="bi bi-grip-vertical" aria-hidden="true"></i></span>' : '') +
                (!isGlobal ? '<button type="button" class="cu-ed-mini" data-act-toggle="' + row.key + '" aria-expanded="' + !!expanded[row.key] + '" title="' + esc(T('Distribution on activity types')) + '"><i class="bi ' + (expanded[row.key] ? 'bi-chevron-down' : 'bi-chevron-right') + '" aria-hidden="true"></i></button>' : '') +
                '<span class="cu-ed-name__text" title="' + esc(rowName(row) + (sub && sub !== rowName(row) ? ' (' + sub + ')' : '') + (row.notes ? '\n' + row.notes : '')) + '">' + esc(rowName(row)) + '</span>' +
                (rowCode(row) ? '<span class="cu-ed-code">' + esc(rowCode(row)) + '</span>' : '') +
                (row.requirement === 2 ? '<abbr class="cu-ed-badge" title="' + esc(T('Optional subject or position')) + '">' + esc(T('Opt.')) + '</abbr>' : '') +
                (row.positionCode ? '<abbr class="cu-ed-badge is-pos" title="' + esc(T('Generic position of the plan')) + '">' + esc(T('pos.')) + '</abbr>' : '') +
                (row.notes ? '<i class="bi bi-chat-left-text cu-ed-note-icon" title="' + esc(row.notes) + '" aria-hidden="true"></i>' : '') +
                (actCount ? '<i class="bi bi-diagram-3 cu-ed-note-icon" title="' + esc(T('Distribution on activity types')) + '" aria-hidden="true"></i>' : '') +
                '<button type="button" class="cu-ed-mini cu-ed-menu-btn" data-row-menu="' + row.key + '" title="' + esc(T('Actions of the row')) + '" aria-label="' + esc(T('Actions of the row') + ': ' + rowName(row)) + '"><i class="bi bi-three-dots-vertical" aria-hidden="true"></i></button>' +
                '</div></th>');
            cols.forEach(function (col, c) {
                var cls = cellClasses(col), text = '', title = '', cell = null;
                if (col.kind === 'cell') {
                    cell = core.findCell(row, col.comp, col.grade);
                    text = core.format(cell, sep, yr());
                    if (savedRow ? core.cellChanged(savedRow, row, col.comp, col.grade) : cell) cls += ' is-changed';
                } else {
                    var cells = cellsOf(row, col.grade);
                    var comp = col.kind === 'gtotal' ? compactComp(row, col.grade) : null;
                    if (col.kind === 'gtotal' && cells.length === 1 && comp != null) { cell = cells[0]; text = core.format(cell, sep, yr()); }
                    else text = totalText(cells);
                    if (col.kind === 'gtotal') {
                        if (comp == null && (cells.length > 1 || !readOnly)) cls += ' is-multi';
                        if (doc.components.some(function (k) { return savedRow ? core.cellChanged(savedRow, row, k, col.grade) : core.findCell(row, k, col.grade); })) cls += ' is-changed';
                    }
                }
                if (cell) {
                    if (cell.notApplicable) cls += ' is-na';
                    else if (cell.kind === core.RANGE) cls += ' is-range';
                    else if (cell.kind === core.ANNUAL) cls += ' is-annual';
                    else if (cell.weekly === 0) cls += ' is-zero';
                    if (cell.requirement === 2) cls += ' is-optional';
                    var note = noteTitle(cell);
                    if (note) { cls += ' has-note'; title = note; }
                    if (!isGlobal && core.undistributed(cell) > 0 && (cell.activities || []).length) {
                        cls += ' has-undistributed';
                        title = (title ? title + '\n' : '') + F('{0} hours not distributed on activities', H(core.undistributed(cell)));
                    }
                    if (!isGlobal && cell.kind === core.FIXED && cell.weekly != null && core.activitiesSum(cell) > cell.weekly) {
                        cls += ' has-overdistributed';
                        title = (title ? title + '\n' : '') + F('The activities add up to {0} hours, more than the subject', H(core.activitiesSum(cell)));
                    }
                }
                if (!target(r, c)) cls += ' is-ro';
                h.push('<td id="cu-c-' + r + '-' + c + '" role="gridcell" class="' + cls + '" data-r="' + r + '" data-c="' + c + '"' +
                    (title ? ' title="' + esc(title) + '"' : '') + '>' + esc(text) + '</td>');
            });
            h.push('</tr>');
            return h.join('');
        }

        function activityRow(v, r) {
            var row = v.row, savedRow = row.key > 0 ? core.findRow(saved, row.key) : null;
            var type = byId.activity[v.activity];
            var h = ['<tr class="cu-ed-act" data-key="' + row.key + '" data-vr="' + r + '">'];
            h.push('<th scope="row" class="cu-ed-name" data-r="' + r + '"><div class="cu-ed-name__in cu-ed-name__act">' +
                '<i class="bi bi-arrow-return-right" aria-hidden="true"></i><span class="cu-ed-name__text">' + esc(type ? type.name : '#' + v.activity) + '</span>' +
                (type && type.code ? '<span class="cu-ed-code">' + esc(type.code) + '</span>' : '') + '</div></th>');
            cols.forEach(function (col, c) {
                var cls = cellClasses(col), value;
                if (col.kind === 'cell') {
                    value = core.activityValue(core.findCell(row, col.comp, col.grade), v.activity);
                    if (savedRow && core.activityValue(core.findCell(savedRow, col.comp, col.grade), v.activity) !== value || !savedRow && value != null) cls += ' is-changed';
                } else value = activitySum(row, col.grade, null, v.activity);
                if (!target(r, c)) cls += ' is-ro';
                h.push('<td id="cu-c-' + r + '-' + c + '" role="gridcell" class="' + cls + '" data-r="' + r + '" data-c="' + c + '">' + esc(H(value)) + '</td>');
            });
            h.push('</tr>');
            return h.join('');
        }

        function refCell(t, ref, attrs, edit) {
            var cmp = core.compare(t, ref);
            var text = ref ? core.formatInterval(ref.weekly != null ? ref.weekly : ref.min, ref.weekly != null ? ref.weekly : ref.max, sep) : '';
            return { text: text, status: cmp ? cmp.status : null, cmp: cmp, attrs: attrs, edit: edit };
        }

        function areaRow(v, r, edit) {
            var a = v.area, key = areaKey(a), collapsed = !!collapsedAreas[key] && !search;
            var h = ['<tr class="cu-ed-area" data-area="' + key + '" data-vr="' + r + '">'];
            h.push('<th scope="rowgroup" class="cu-ed-name" data-r="' + r + '"><div class="cu-ed-name__in">' +
                (edit && a != null ? '<span class="cu-ed-handle" draggable="true" data-drag-area="' + a + '" title="' + esc(T('Drag to move the area')) + '"><i class="bi bi-grip-vertical" aria-hidden="true"></i></span>' : '') +
                '<button type="button" class="cu-ed-mini" data-area-toggle="' + key + '" aria-expanded="' + !collapsed + '" title="' + esc(collapsed ? T('Expand') : T('Collapse')) + '"><i class="bi ' + (collapsed ? 'bi-chevron-right' : 'bi-chevron-down') + '" aria-hidden="true"></i></button>' +
                '<span class="cu-ed-name__text">' + esc(areaName(a)) + '</span>' +
                '<span class="cu-ed-count" title="' + esc(T('Number of subjects')) + '">' + v.count + '</span>' +
                (edit ? '<button type="button" class="cu-ed-mini" data-area-add="' + key + '" title="' + esc(T('Add a subject in this area')) + '" aria-label="' + esc(T('Add a subject in this area') + ': ' + areaName(a)) + '"><i class="bi bi-plus-lg" aria-hidden="true"></i></button>' : '') +
                (edit ? '<button type="button" class="cu-ed-mini cu-ed-menu-btn" data-area-menu="' + key + '" title="' + esc(T('Actions of the area')) + '" aria-label="' + esc(T('Actions of the area') + ': ' + areaName(a)) + '"><i class="bi bi-three-dots-vertical" aria-hidden="true"></i></button>' : '') +
                '</div></th>');
            cols.forEach(function (col, c) {
                var comp = col.kind === 'cell' ? col.comp : null;
                var t = core.areaTotal(doc, a, col.grade, comp);
                var ref = a == null ? null : core.findReference(doc, col.grade, comp, a);
                var cmp = core.compare(t, ref);
                var text = t.subjects || t.min || t.max ? core.formatInterval(t.min, t.max, sep) : '';
                if (t.annual) text += (text ? ' + ' : '') + t.annual + '/' + yr();
                var refText = ref ? core.formatInterval(ref.weekly != null ? ref.weekly : ref.min, ref.weekly != null ? ref.weekly : ref.max, sep) : '';
                var title = T('Subtotal of the area') + (ref ? '\n' + T('Reference of the area') + ': ' + refText + (ref.notes ? ' (' + ref.notes + ')' : '') : '') +
                    (a != null && edit ? '\n' + T('Click to set a reference (e.g. a budget of optional hours).') : '');
                h.push('<td class="' + cellClasses(col) + ' cu-ed-sub' + (cmp ? ' ref-' + cmp.status : '') + (a != null && edit ? ' is-clickable' : '') + '"' +
                    (a != null ? ' data-ref-grade="' + col.grade + '" data-ref-comp="' + (comp == null ? '' : comp) + '" data-ref-area="' + a + '"' : '') +
                    ' title="' + esc(title) + '">' + esc(text) + (refText ? '<span class="cu-ed-ref"> / ' + esc(refText) + '</span>' : '') + '</td>');
            });
            h.push('</tr>');
            return h.join('');
        }

        function footRows(edit) {
            var totals = cols.map(function (col) {
                return col.kind === 'cell' ? core.componentTotal(doc, col.grade, col.comp) : core.gradeTotal(doc, col.grade);
            });
            var refs = cols.map(function (col) { return core.findReference(doc, col.grade, col.kind === 'cell' ? col.comp : null, null); });
            var anyAnnual = totals.some(function (t) { return t.annual > 0; });
            // Shown once the plan distributes hours on activities (a total may stay undistributed).
            var anyUndistributed = !isGlobal && doc.rows.some(function (r) { return r.cells.some(function (c) { return (c.activities || []).length > 0; }); })
                && totals.some(function (t) { return t.undistributed > 0; });
            var anyRef = refs.some(Boolean);
            var rows = [];
            function line(cls, label, title, cell) {
                var h = ['<tr class="' + cls + '"><th scope="row" class="cu-ed-name" title="' + esc(title || label) + '">' + esc(label) + '</th>'];
                cols.forEach(function (col, c) { h.push(cell(col, c)); });
                rows.push(h.join('') + '</tr>');
            }
            line('cu-ed-f-total', T('Weekly hours'), T('Total of the weekly hours: an interval counts with its minimum and its maximum'), function (col, c) {
                var t = totals[c];
                return '<td class="' + cellClasses(col) + '" data-fc="' + c + '">' + esc(t.subjects || t.max ? core.formatInterval(t.min, t.max, sep) : '') + '</td>';
            });
            if (anyAnnual) line('cu-ed-f-annual', T('Annual hours'), T('Annual volumes, never converted into weekly hours'), function (col, c) {
                return '<td class="' + cellClasses(col) + '" data-fc="' + c + '">' + esc(totals[c].annual ? totals[c].annual + '/' + yr() : '') + '</td>';
            });
            line('cu-ed-f-count', T('Subjects'), T('Number of subjects with hours'), function (col, c) {
                return '<td class="' + cellClasses(col) + '" data-fc="' + c + '">' + (totals[c].subjects || '') + '</td>';
            });
            if (anyUndistributed) line('cu-ed-f-undist', T('Not distributed'), T('Hours not yet distributed on activity types (allowed)'), function (col, c) {
                return '<td class="' + cellClasses(col) + '" data-fc="' + c + '">' + esc(totals[c].undistributed ? H(totals[c].undistributed) : '') + '</td>';
            });
            line('cu-ed-f-ref', T('Reference'), T('Reference total of the framework plan (not added to the subjects)'), function (col, c) {
                var ref = refs[c];
                var text = ref ? core.formatInterval(ref.weekly != null ? ref.weekly : ref.min, ref.weekly != null ? ref.weekly : ref.max, sep) : '';
                var comp = col.kind === 'cell' ? col.comp : '';
                return '<td class="' + cellClasses(col) + (edit ? ' is-clickable' : '') + '" data-fc="' + c + '" data-ref-grade="' + col.grade + '" data-ref-comp="' + comp + '" data-ref-area=""' +
                    ' title="' + esc((ref && ref.notes ? ref.notes + '\n' : '') + (edit ? T('Click to set the reference total.') : '')) + '">' +
                    (text ? esc(text) : edit ? '<span class="cu-ed-placeholder">+</span>' : '') + '</td>';
            });
            if (anyRef) line('cu-ed-f-diff', T('Difference'), T('Entered hours compared with the reference'), function (col, c) {
                var cmp = core.compare(totals[c], refs[c]);
                if (!cmp) return '<td class="' + cellClasses(col) + '" data-fc="' + c + '"></td>';
                var d = cmp.status === 'ok' ? '✓' : cmp.diffMin === cmp.diffMax ? signed(cmp.diffMin) : signed(cmp.diffMin) + ' … ' + signed(cmp.diffMax);
                var label = cmp.status === 'ok' ? T('Within the reference') : cmp.status === 'incomplete' ? T('Below the reference') : T('Above the reference');
                return '<td class="' + cellClasses(col) + ' ref-' + cmp.status + '" data-fc="' + c + '" title="' + esc(label) + '">' + esc(d) + '</td>';
            });
            return rows.join('');
        }

        function signed(v) { return (v > 0 ? '+' : v < 0 ? '−' : '') + H(Math.abs(v)); }

        /** Sticky header rows and footer rows: offsets measured after drawing. */
        function stick() {
            var top = 0;
            table.querySelectorAll('thead tr').forEach(function (tr) {
                tr.querySelectorAll('th').forEach(function (th) { th.style.top = top + 'px'; });
                top += tr.getBoundingClientRect().height;
            });
            var bottom = 0;
            var rows = Array.prototype.slice.call(table.querySelectorAll('tfoot tr')).reverse();
            rows.forEach(function (tr) {
                tr.querySelectorAll('th, td').forEach(function (cell) { cell.style.bottom = bottom + 'px'; });
                bottom += tr.getBoundingClientRect().height;
            });
        }

        // ------------------------------------------------------------ selection

        function firstCellRow() { for (var i = 0; i < vis.length; i++) if (isCellRow(i)) return i; return -1; }

        function selectFirst() {
            var r = firstCellRow();
            sel = r >= 0 && cols.length ? { ar: r, ac: 0, r: r, c: 0 } : null;
            paintSelection();
        }

        function clampSelection() {
            var last = cols.length - 1;
            if (!vis.length || last < 0) { sel = null; return; }
            function fix(r) {
                r = Math.min(Math.max(r, 0), vis.length - 1);
                if (isCellRow(r)) return r;
                for (var d = 1; d < vis.length; d++) {
                    if (isCellRow(r + d)) return r + d;
                    if (isCellRow(r - d)) return r - d;
                }
                return -1;
            }
            sel.r = fix(sel.r); sel.ar = fix(sel.ar);
            if (sel.r < 0) { sel = null; return; }
            sel.c = Math.min(Math.max(sel.c, 0), last); sel.ac = Math.min(Math.max(sel.ac, 0), last);
        }

        function rect() {
            return {
                r0: Math.min(sel.ar, sel.r), r1: Math.max(sel.ar, sel.r),
                c0: Math.min(sel.ac, sel.c), c1: Math.max(sel.ac, sel.c)
            };
        }

        function paintSelection() {
            table.querySelectorAll('.is-sel, .is-active, .is-col, .is-row').forEach(function (el) {
                el.classList.remove('is-sel', 'is-active', 'is-col', 'is-row', 'sel-t', 'sel-b', 'sel-l', 'sel-r');
                el.removeAttribute('aria-selected');
            });
            var gear = table.querySelector('.cu-ed-gear');
            if (gear) gear.remove();
            if (!sel) { grid.removeAttribute('aria-activedescendant'); return; }
            var q = rect();
            for (var r = q.r0; r <= q.r1; r++) {
                if (!isCellRow(r)) continue;
                for (var c = q.c0; c <= q.c1; c++) {
                    var td = cellEls[r] && cellEls[r][c];
                    if (!td) continue;
                    td.classList.add('is-sel');
                    td.setAttribute('aria-selected', 'true');
                    if (r === q.r0 || !isCellRow(r - 1)) td.classList.add('sel-t');
                    if (r === q.r1 || !isCellRow(r + 1)) td.classList.add('sel-b');
                    if (c === q.c0) td.classList.add('sel-l');
                    if (c === q.c1) td.classList.add('sel-r');
                }
            }
            var active = cellEls[sel.r] && cellEls[sel.r][sel.c];
            if (!active) return;
            active.classList.add('is-active');
            grid.setAttribute('aria-activedescendant', active.id);
            var tr = active.parentNode;
            tr.classList.add('is-row');
            table.querySelectorAll('[data-hc="' + sel.c + '"], [data-fc="' + sel.c + '"]').forEach(function (el) { el.classList.add('is-col'); });
            var v = vis[sel.r];
            if (v.type === 'row' && (cols[sel.c].kind === 'cell' || cols[sel.c].kind === 'gtotal') && (target(sel.r, sel.c) || readOnly)) {
                var b = document.createElement('button');
                b.type = 'button';
                b.className = 'cu-ed-gear';
                b.setAttribute('data-gear', '');
                b.title = T('Properties of the cell') + ' (Alt+Enter)';
                b.setAttribute('aria-label', T('Properties of the cell'));
                b.innerHTML = '<i class="bi bi-gear" aria-hidden="true"></i>';
                active.appendChild(b);
            }
        }

        function describeActive() {
            if (!sel || !isCellRow(sel.r)) return '';
            var v = vis[sel.r], col = cols[sel.c], td = cellEls[sel.r][sel.c];
            var what = col.kind === 'cell' ? compCode(col.comp) : T('Total');
            var name = rowName(v.row) + (v.type === 'act' ? ' › ' + (byId.activity[v.activity] ? byId.activity[v.activity].name : '') : '');
            var value = td ? td.textContent.trim() : '';
            return name + ', ' + T('Grade') + ' ' + gradeName(col.grade) + ', ' + what + ': ' + (value || T('empty (cell)'));
        }

        function ensureVisible() {
            if (!sel) return;
            var td = cellEls[sel.r] && cellEls[sel.r][sel.c];
            if (!td) return;
            var box = grid.getBoundingClientRect(), cell = td.getBoundingClientRect();
            var head = table.tHead ? table.tHead.getBoundingClientRect().height : 0;
            var footH = table.tFoot ? table.tFoot.getBoundingClientRect().height : 0;
            var first = table.querySelector('tbody th.cu-ed-name');
            var left = first ? first.getBoundingClientRect().width : 0;
            if (cell.top < box.top + head) grid.scrollTop -= box.top + head - cell.top;
            else if (cell.bottom > box.bottom - footH) grid.scrollTop += cell.bottom - (box.bottom - footH);
            if (cell.left < box.left + left) grid.scrollLeft -= box.left + left - cell.left;
            else if (cell.right > box.right) grid.scrollLeft += cell.right - box.right;
        }

        function select(r, c, extend) {
            if (!isCellRow(r)) return;
            if (!sel || !extend) sel = { ar: r, ac: c, r: r, c: c };
            else { sel.r = r; sel.c = c; }
            paintSelection();
            ensureVisible();
            if (live) live.textContent = describeActive();
        }

        function move(dr, dc, extend) {
            if (!sel) { selectFirst(); return; }
            var r = sel.r, c = Math.min(Math.max(sel.c + dc, 0), cols.length - 1);
            if (dr) {
                var step = dr > 0 ? 1 : -1, n = Math.abs(dr), next = r;
                while (n > 0) {
                    var probe = next + step;
                    while (probe >= 0 && probe < vis.length && !isCellRow(probe)) probe += step;
                    if (probe < 0 || probe >= vis.length) break;
                    next = probe; n--;
                }
                r = next;
            }
            select(r, c, extend);
        }

        /** Targets of the selected rectangle, line by line (null where a cell cannot be edited). */
        function selectionGrid() {
            if (!sel) return [];
            var q = rect(), lines = [];
            for (var r = q.r0; r <= q.r1; r++) {
                if (!isCellRow(r)) continue;
                var line = [];
                for (var c = q.c0; c <= q.c1; c++) line.push(target(r, c));
                lines.push(line);
            }
            return lines;
        }

        function selectionTargets() {
            var out = [];
            selectionGrid().forEach(function (line) { line.forEach(function (t) { out.push(t); }); });
            return out;
        }

        // ------------------------------------------------------------ changes

        function change(fn) {
            if (readOnly || busy) return false;
            var before = JSON.stringify(doc), future = undo.future.slice();
            undo.push(doc);
            fn();
            if (JSON.stringify(doc) === before) {
                undo.past.pop();
                undo.future = future;
                return false;
            }
            afterChange();
            return true;
        }

        function afterChange() {
            closePop();
            render();
            scheduleCheck();
        }

        function doUndo() {
            if (readOnly || busy) return;
            cancelEdit();
            var d = undo.undo(doc);
            if (d) { doc = d; afterChange(); announce(T('Undone.')); }
        }

        function doRedo() {
            if (readOnly || busy) return;
            cancelEdit();
            var d = undo.redo(doc);
            if (d) { doc = d; afterChange(); announce(T('Redone.')); }
        }

        function refusedMessage(n) {
            if (n > 0) toast(F('{0} cells did not accept the value (e.g. activities need a fixed weekly value of the subject).', n), 'warn');
        }

        function parseFor(t, text) {
            var p = core.parse(text);
            if (p.error) {
                return { error: p.error === 'negative' ? T('Negative values are not allowed.') : p.error === 'limit' ? T('At most 60 weekly hours and 2000 annual hours.')
                    : T('Invalid value. Examples: 2, 0,5, 1-3 (interval), 36/an (annual), x (does not apply).') };
            }
            if (p.empty) return { value: null };
            if (t && t.activity) {
                if (p.value.notApplicable || p.value.kind !== core.FIXED) return { error: T('The activities take fixed weekly hours (e.g. 1 or 0,5).') };
                return { value: p.value.weekly };
            }
            return { value: p.value };
        }

        // ------------------------------------------------------------ editing in a cell

        function currentText(t) {
            if (t.activity) return H(core.read(doc, t));
            return core.format(core.findCell(core.findRow(doc, t.key), t.comp, t.grade), sep, yr());
        }

        function startEdit(initial) {
            if (!sel || busy) return;
            var t = target(sel.r, sel.c), col = cols[sel.c], v = vis[sel.r];
            if (!t) {
                if (v && v.type === 'row' && col.kind === 'gtotal') { openDistribution(sel.r, sel.c); return; }
                if (!readOnly && col.kind === 'total') toast(T('The totals are calculated. Edit the components, or use the compact mode.'), 'info');
                else if (!readOnly && v && v.type === 'act') toast(T('Activities are distributed only from a fixed weekly value of the subject.'), 'info');
                return;
            }
            var td = cellEls[sel.r][sel.c];
            var input = document.createElement('input');
            input.type = 'text';
            input.className = 'cu-ed-input';
            input.setAttribute('aria-label', describeActive());
            input.autocomplete = 'off';
            input.value = initial != null ? initial : currentText(t);
            var g = td.querySelector('.cu-ed-gear');
            if (g) g.remove();
            td.appendChild(input);
            td.classList.add('is-editing');
            editing = { td: td, input: input, target: t, typed: initial != null };
            input.focus();
            if (initial == null) input.select();
            else input.setSelectionRange(input.value.length, input.value.length);
            input.addEventListener('keydown', onEditKey);
            input.addEventListener('blur', function () {
                if (editing && editing.input === input && !commit(false)) cancelEdit();
            });
        }

        function cancelEdit() {
            if (!editing) return;
            var e = editing;
            editing = null;
            e.input.remove();
            e.td.classList.remove('is-editing');
            hideTip();
            paintSelection();
            grid.focus({ preventScroll: true });
        }

        function commit(all) {
            if (!editing) return true;
            var e = editing, res = parseFor(e.target, e.input.value);
            if (res.error) {
                e.input.classList.add('is-invalid');
                showTip(e.td, res.error);
                return false;
            }
            editing = null;
            hideTip();
            e.input.remove();
            e.td.classList.remove('is-editing');
            var targets = all ? selectionTargets() : [e.target];
            var refused = 0;
            var changed = change(function () { refused = core.applyAll(doc, targets, res.value); });
            if (!changed) paintSelection();
            refusedMessage(refused);
            grid.focus({ preventScroll: true });
            return true;
        }

        function onEditKey(event) {
            var k = event.key;
            if (k === 'Escape') { event.preventDefault(); event.stopPropagation(); cancelEdit(); return; }
            if (k === 'Enter') {
                event.preventDefault(); event.stopPropagation();
                var all = event.ctrlKey || event.metaKey;
                if (commit(all) && !all) move(event.shiftKey ? -1 : 1, 0, false);
                return;
            }
            if (k === 'Tab') {
                event.preventDefault(); event.stopPropagation();
                if (commit(false)) move(0, event.shiftKey ? -1 : 1, false);
                return;
            }
            if (editing && editing.typed && (k === 'ArrowUp' || k === 'ArrowDown' || k === 'ArrowLeft' || k === 'ArrowRight')) {
                event.preventDefault(); event.stopPropagation();
                if (commit(false)) move(k === 'ArrowUp' ? -1 : k === 'ArrowDown' ? 1 : 0, k === 'ArrowLeft' ? -1 : k === 'ArrowRight' ? 1 : 0, false);
                return;
            }
            if (editing) editing.input.classList.remove('is-invalid');
            event.stopPropagation();
        }

        var tip = null;
        function showTip(td, text) {
            hideTip();
            tip = document.createElement('div');
            tip.className = 'cu-ed-tip';
            tip.setAttribute('role', 'alert');
            tip.textContent = text;
            root.appendChild(tip);
            var a = td.getBoundingClientRect(), b = root.getBoundingClientRect();
            tip.style.left = Math.max(8, Math.min(a.left - b.left, b.width - 320)) + 'px';
            tip.style.top = (a.bottom - b.top + 4) + 'px';
        }
        function hideTip() { if (tip) { tip.remove(); tip = null; } }

        // ------------------------------------------------------------ operations on the selection

        function clearSelection() {
            var refused = 0;
            change(function () { refused = core.clearAll(doc, selectionTargets()); });
        }

        function fill(down) {
            var lines = selectionGrid(), refused = 0;
            if (!lines.length) return;
            if (down && lines.length < 2 || !down && lines[0].length < 2) {
                toast(down ? T('Select at least two rows to fill down.') : T('Select at least two columns to fill right.'), 'info');
                return;
            }
            change(function () { refused = down ? core.fillDown(doc, lines) : core.fillRight(doc, lines); });
            refusedMessage(refused);
        }

        function applyToSelection() {
            if (!sel || readOnly) return;
            var targets = selectionTargets();
            if (!targets.some(Boolean)) { toast(T('The selection has no editable cells.'), 'info'); return; }
            var td = cellEls[sel.r][sel.c];
            var anyActivity = targets.some(function (t) { return t && t.activity; });
            openPop(td, '<form class="cu-ed-form" data-form="apply"><h3 class="cu-ed-pop__title">' + esc(T('Same value in the whole selection')) + '</h3>' +
                '<label class="form-label small">' + esc(T('Value')) + '<input class="form-control form-control-sm" name="value" autocomplete="off" placeholder="2 · 0,5 · 1-3 · 36/an · x"></label>' +
                '<p class="small text-muted mb-2">' + esc(F('{0} cells. An empty value clears them.', targets.filter(Boolean).length)) + '</p>' +
                '<div class="cu-ed-pop__err" hidden></div>' +
                '<div class="cu-ed-pop__actions"><button type="submit" class="btn btn-sm btn-primary">' + esc(T('Apply')) + '</button>' +
                '<button type="button" class="btn btn-sm btn-light" data-pop-close>' + esc(T('Cancel')) + '</button></div></form>', function (form) {
                form.addEventListener('submit', function (event) {
                    event.preventDefault();
                    var res = parseFor(anyActivity && targets.every(function (t) { return !t || t.activity; }) ? { activity: 1 } : null, form.value.value);
                    if (res.error) { popError(form, res.error); return; }
                    var refused = 0;
                    change(function () { refused = core.applyAll(doc, targets, res.value); });
                    closePop();
                    refusedMessage(refused);
                    grid.focus({ preventScroll: true });
                });
            });
        }

        function toTsv(lines) {
            return lines.map(function (line) { return line.join('\t'); }).join('\r\n');
        }

        function onCopy(event, cut) {
            if (!sel || editing || !overlay.isConnected || !gridFocused()) return;
            var q = rect(), text = [], values = [];
            for (var r = q.r0; r <= q.r1; r++) {
                if (!isCellRow(r)) continue;
                var line = [], vline = [];
                for (var c = q.c0; c <= q.c1; c++) {
                    var td = cellEls[r][c];
                    line.push(td ? td.textContent.trim() : '');
                    var t = target(r, c);
                    vline.push(t ? core.clone(core.read(doc, t)) : null);
                }
                text.push(line);
                values.push(vline);
            }
            var tsv = toTsv(text);
            clip = { text: tsv, values: values };
            event.clipboardData.setData('text/plain', tsv);
            event.preventDefault();
            if (cut) clearSelection();
            announce(cut ? T('Cut.') : T('Copied.'));
        }

        function onPaste(event) {
            if (!sel || editing || readOnly || !gridFocused()) return;
            event.preventDefault();
            var text = event.clipboardData.getData('text/plain') || '';
            var values;
            if (clip && clip.text === text.replace(/\r?\n$/, '')) values = clip.values;
            else {
                var lines = text.replace(/\r?\n$/, '').split(/\r?\n/).map(function (l) { return l.split('\t'); });
                var bad = 0;
                values = lines.map(function (line) {
                    return line.map(function (cell) {
                        var p = core.parse(cell);
                        if (p.error) { bad++; return undefined; }
                        return p.empty ? null : p.value;
                    });
                });
                if (bad) { toast(F('{0} pasted values are not valid hours; nothing was pasted.', bad), 'error'); return; }
            }
            if (!values.length || !values[0].length) return;
            // A selection smaller than the pasted block grows to its size (from the top left cell);
            // a larger one receives the block repeated.
            var q = rect(), lines = selectionGrid();
            if (lines.length < values.length || q.c1 - q.c0 + 1 < values[0].length) {
                var endR = q.r0;
                for (var i = 1; i < values.length; i++) {
                    var probe = endR + 1;
                    while (probe < vis.length && !isCellRow(probe)) probe++;
                    if (probe >= vis.length) break;
                    endR = probe;
                }
                sel = { ar: q.r0, ac: q.c0, r: endR, c: Math.min(cols.length - 1, q.c0 + values[0].length - 1) };
            }
            var refused = 0, lines2 = selectionGrid();
            change(function () { refused = core.paste(doc, lines2, values); });
            refusedMessage(refused);
            announce(T('Pasted.'));
        }

        function gridFocused() {
            return document.activeElement === grid || (grid && grid.contains(document.activeElement) && !/^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement.tagName));
        }

        // ------------------------------------------------------------ rows and areas

        function nextKey() {
            var min = 0;
            doc.rows.forEach(function (r) { if (r.key < min) min = r.key; });
            return min - 1;
        }

        function ensureAreaListed(a) {
            if (a != null && doc.areas.indexOf(a) < 0) doc.areas.push(a);
        }

        function normalizeAreas() {
            doc.areas = core.areaSequence(doc).filter(function (a) { return a != null; });
        }

        function removeRow(key) {
            var row = core.findRow(doc, key);
            if (!row) return;
            var go = function () {
                change(function () { doc.rows = doc.rows.filter(function (r) { return r.key !== key; }); core.renumber(doc); });
                announce(T('The row was removed.'));
            };
            if (row.cells.length) confirmDialog(F('Remove {0} and its hours from the plan?', rowName(row)), T('Remove'), 'btn-danger').then(function (ok) { if (ok) go(); });
            else go();
        }

        function moveRowBy(key, step) {
            var row = core.findRow(doc, key);
            if (!row) return;
            var list = core.rowsOf(doc, row.areaId), i = list.indexOf(row);
            if (step < 0 && i > 0) change(function () { core.moveRow(doc, key, list[i - 1].key, row.areaId); });
            if (step > 0 && i < list.length - 1) change(function () { core.moveRow(doc, key, i + 2 < list.length ? list[i + 2].key : null, row.areaId); });
        }

        function moveAreaBy(a, step) {
            change(function () {
                normalizeAreas();
                var i = doc.areas.indexOf(a);
                if (i < 0) return;
                if (step < 0 && i > 0) core.moveArea(doc, a, doc.areas[i - 1]);
                if (step > 0 && i < doc.areas.length - 1) core.moveArea(doc, a, i + 2 < doc.areas.length ? doc.areas[i + 2] : null);
            });
        }

        function removeArea(a) {
            if (core.rowsOf(doc, a).length) { toast(T('Only an area without subjects can be removed from the plan.'), 'info'); return; }
            change(function () {
                doc.areas = doc.areas.filter(function (x) { return x !== a; });
                doc.references = doc.references.filter(function (r) { return r.areaId !== a; });
            });
        }

        function selectRow(key) {
            for (var r = 0; r < vis.length; r++) {
                if (vis[r].type === 'row' && vis[r].key === key) {
                    var c = 0;
                    for (var i = 0; i < cols.length; i++) if (target(r, i)) { c = i; break; }
                    select(r, c, false);
                    return r;
                }
            }
            return -1;
        }

        // ------------------------------------------------------------ popover

        var popAnchor = null;
        function openPop(anchor, html, setup) {
            closePop();
            pop.innerHTML = html;
            pop.hidden = false;
            popAnchor = anchor;
            var a = anchor.getBoundingClientRect(), b = root.getBoundingClientRect();
            var w = pop.offsetWidth, h = pop.offsetHeight;
            var left = Math.min(Math.max(8, a.left - b.left), b.width - w - 8);
            var top = a.bottom - b.top + 4;
            if (top + h > b.height - 8) top = Math.max(8, a.top - b.top - h - 4);
            pop.style.left = left + 'px';
            pop.style.top = top + 'px';
            if (setup) setup(pop.firstElementChild);
            var first = pop.querySelector('input:not([type=hidden]):not([disabled]), select:not([disabled]), textarea:not([disabled]), button');
            if (first) first.focus();
        }

        function closePop() {
            if (pop && !pop.hidden) {
                pop.hidden = true;
                pop.innerHTML = '';
                popAnchor = null;
            }
        }

        function popError(form, text) {
            var box = form.querySelector('.cu-ed-pop__err');
            if (!box) return;
            box.hidden = false;
            box.textContent = text;
        }

        function menu(anchor, items) {
            openPop(anchor, '<div class="cu-ed-menu" role="menu">' + items.map(function (it, i) {
                return '<button type="button" role="menuitem" class="cu-ed-menu__item' + (it.danger ? ' is-danger' : '') + '" data-mi="' + i + '"' + (it.disabled ? ' disabled' : '') + '>' +
                    '<i class="bi ' + it.icon + '" aria-hidden="true"></i> ' + esc(it.text) + '</button>';
            }).join('') + '</div>', function (box) {
                box.addEventListener('click', function (event) {
                    var b = event.target.closest('[data-mi]');
                    if (!b) return;
                    closePop();
                    items[+b.getAttribute('data-mi')].run();
                });
            });
        }

        function rowMenu(anchor, key) {
            var row = core.findRow(doc, key);
            if (!row) return;
            var items = [{ icon: 'bi-pencil', text: T('Properties of the row'), run: function () { rowDialog(key); } }];
            if (!isGlobal) items.push({ icon: 'bi-diagram-3', text: expanded[key] ? T('Hide the activities') : T('Distribute on activities'), run: function () { toggleActivities(key); } });
            if (!readOnly) {
                items.push({ icon: 'bi-arrow-up', text: T('Move up'), run: function () { moveRowBy(key, -1); } });
                items.push({ icon: 'bi-arrow-down', text: T('Move down'), run: function () { moveRowBy(key, 1); } });
                items.push({ icon: 'bi-trash', text: T('Remove from the plan'), danger: true, run: function () { removeRow(key); } });
            }
            menu(anchor, items);
        }

        function areaMenu(anchor, a) {
            menu(anchor, [
                { icon: 'bi-plus-lg', text: T('Add a subject in this area'), run: function () { addSubjectDialog(a); } },
                { icon: 'bi-arrow-up', text: T('Move up'), disabled: a == null, run: function () { moveAreaBy(a, -1); } },
                { icon: 'bi-arrow-down', text: T('Move down'), disabled: a == null, run: function () { moveAreaBy(a, 1); } },
                { icon: 'bi-x-lg', text: T('Remove the area from the plan'), danger: true, disabled: a == null || core.rowsOf(doc, a).length > 0, run: function () { removeArea(a); } }
            ]);
        }

        function toggleActivities(key) {
            expanded[key] = !expanded[key];
            render();
        }

        // ---- properties of a cell

        function openProperties() {
            if (!sel || !isCellRow(sel.r) || vis[sel.r].type !== 'row') return;
            var v = vis[sel.r], col = cols[sel.c];
            var comp = col.kind === 'cell' ? col.comp : compactComp(v.row, col.grade);
            if (comp == null) { openDistribution(sel.r, sel.c); return; }
            var cell = core.findCell(v.row, comp, col.grade) || core.emptyCell(comp, col.grade);
            var exists = !!core.findCell(v.row, comp, col.grade);
            var kind = !exists ? 'empty' : cell.notApplicable ? 'na' : String(cell.kind);
            var ro = readOnly ? ' disabled' : '';
            var td = cellEls[sel.r][sel.c];
            var reqName = v.row.requirement === 2 ? T('Optional (row)') : T('Mandatory (row)');
            openPop(td,
                '<form class="cu-ed-form cu-ed-props" data-form="props">' +
                '<h3 class="cu-ed-pop__title">' + esc(rowName(v.row)) + '</h3>' +
                '<p class="cu-ed-pop__sub">' + esc(T('Grade') + ' ' + gradeName(col.grade) + ' · ' + compName(comp)) + '</p>' +
                '<label class="form-label small w-100">' + esc(T('Type of value')) + '<select class="form-select form-select-sm" name="kind"' + ro + '>' +
                opt('1', T('Fixed weekly hours'), kind) + opt('2', T('Weekly interval (min–max)'), kind) + opt('3', T('Annual volume'), kind) +
                opt('na', T('Does not apply'), kind) + opt('empty', T('Empty'), kind) + '</select></label>' +
                '<div class="cu-ed-props__row" data-k="1"><label class="form-label small">' + esc(T('Weekly hours')) + '<input class="form-control form-control-sm" name="weekly" inputmode="decimal" value="' + esc(H(cell.weekly)) + '"' + ro + '></label></div>' +
                '<div class="cu-ed-props__row" data-k="2"><label class="form-label small">' + esc(T('Minimum')) + '<input class="form-control form-control-sm" name="min" inputmode="decimal" value="' + esc(H(cell.min)) + '"' + ro + '></label>' +
                '<label class="form-label small">' + esc(T('Maximum')) + '<input class="form-control form-control-sm" name="max" inputmode="decimal" value="' + esc(H(cell.max)) + '"' + ro + '></label></div>' +
                '<div class="cu-ed-props__row" data-k="3"><label class="form-label small">' + esc(T('Annual hours')) + '<input class="form-control form-control-sm" name="annual" inputmode="numeric" value="' + esc(cell.annual == null ? '' : cell.annual) + '"' + ro + '></label>' +
                '<p class="small text-muted mb-0">' + esc(T('Annual hours are never converted into weekly hours.')) + '</p></div>' +
                '<label class="form-label small w-100" data-k-any>' + esc(T('Mandatory / optional')) + '<select class="form-select form-select-sm" name="requirement"' + ro + '>' +
                opt('', F('As the row ({0})', reqName), String(cell.requirement || '')) + opt('1', T('Mandatory'), String(cell.requirement || '')) + opt('2', T('Optional (requirement)'), String(cell.requirement || '')) + '</select></label>' +
                '<label class="form-label small w-100" data-k-any>' + esc(T('Notes')) + '<textarea class="form-control form-control-sm" name="notes" rows="2" maxlength="500"' + ro + '>' + esc(cell.notes || '') + '</textarea></label>' +
                '<label class="form-label small w-100" data-k-any>' + esc(T('Methodological notes')) + '<textarea class="form-control form-control-sm" name="methodNotes" rows="2" maxlength="1000"' + ro + '>' + esc(cell.methodNotes || '') + '</textarea></label>' +
                '<div class="cu-ed-pop__err" hidden></div>' +
                '<div class="cu-ed-pop__actions">' + (readOnly ? '' : '<button type="submit" class="btn btn-sm btn-primary">' + esc(T('Apply')) + '</button>') +
                '<button type="button" class="btn btn-sm btn-light" data-pop-close>' + esc(readOnly ? T('Close') : T('Cancel')) + '</button></div></form>',
                function (form) {
                    function sync() {
                        var k = form.kind.value;
                        form.querySelectorAll('[data-k]').forEach(function (el) { el.hidden = el.getAttribute('data-k') !== k; });
                        form.querySelectorAll('[data-k-any]').forEach(function (el) { el.hidden = k === 'empty'; });
                    }
                    sync();
                    form.kind.addEventListener('change', sync);
                    form.addEventListener('submit', function (event) {
                        event.preventDefault();
                        var k = form.kind.value, value = null;
                        function num(input) {
                            var p = core.parse(input.value);
                            if (p.empty) return null;
                            if (p.error || p.value.kind !== core.FIXED) return NaN;
                            return p.value.weekly;
                        }
                        if (k === '1') {
                            var w = num(form.weekly);
                            if (w == null || isNaN(w)) { popError(form, T('Enter the weekly hours (between 0 and 60, e.g. 0,5).')); return; }
                            value = { kind: core.FIXED, weekly: w };
                        } else if (k === '2') {
                            var mn = num(form.min), mx = num(form.max);
                            if (isNaN(mn) || isNaN(mx) || mn == null && mx == null) { popError(form, T('Enter the minimum and/or the maximum (between 0 and 60).')); return; }
                            if (mn != null && mx != null && mn > mx) { popError(form, T('The minimum is greater than the maximum.')); return; }
                            value = { kind: core.RANGE, min: mn, max: mx };
                        } else if (k === '3') {
                            var an = form.annual.value.trim();
                            if (!/^\d+$/.test(an) || +an > core.MAX_ANNUAL) { popError(form, T('Enter the annual hours (a whole number, at most 2000).')); return; }
                            value = { kind: core.ANNUAL, annual: +an };
                        } else if (k === 'na') value = { notApplicable: true };
                        var key = v.key;
                        change(function () {
                            core.setValue(doc, key, comp, col.grade, value);
                            var c2 = core.findCell(core.findRow(doc, key), comp, col.grade);
                            if (c2) {
                                c2.requirement = form.requirement.value ? +form.requirement.value : null;
                                c2.notes = form.notes.value.trim() || null;
                                c2.methodNotes = form.methodNotes.value.trim() || null;
                            }
                        });
                        closePop();
                        grid.focus({ preventScroll: true });
                    });
                });
        }

        function opt(value, text, current) {
            return '<option value="' + esc(value) + '"' + (String(current) === String(value) ? ' selected' : '') + '>' + esc(text) + '</option>';
        }

        // ---- distribution of a total on components (compact mode)

        function openDistribution(r, c) {
            var v = vis[r], col = cols[c];
            if (!v || v.type !== 'row') return;
            var row = v.row, ro = readOnly ? ' disabled' : '';
            var comps = unique(doc.components.concat(cellsOf(row, col.grade).map(function (x) { return x.componentId; })));
            openPop(cellEls[r][c],
                '<form class="cu-ed-form" data-form="dist"><h3 class="cu-ed-pop__title">' + esc(rowName(row)) + '</h3>' +
                '<p class="cu-ed-pop__sub">' + esc(T('Grade') + ' ' + gradeName(col.grade) + ' · ' + T('hours on components')) + '</p>' +
                comps.map(function (k) {
                    return '<label class="cu-ed-dist"><abbr title="' + esc(compName(k)) + '">' + esc(compCode(k)) + '</abbr><span class="small text-muted">' + esc(compName(k)) + '</span>' +
                        '<input class="form-control form-control-sm" data-comp="' + k + '" value="' + esc(core.format(core.findCell(row, k, col.grade), sep, yr())) + '"' + ro + ' autocomplete="off"></label>';
                }).join('') +
                '<p class="small text-muted mb-2">' + esc(T('The total is never split automatically: enter the hours of each component.')) + '</p>' +
                '<div class="cu-ed-pop__err" hidden></div>' +
                '<div class="cu-ed-pop__actions">' + (readOnly ? '' : '<button type="submit" class="btn btn-sm btn-primary">' + esc(T('Apply')) + '</button>') +
                '<button type="button" class="btn btn-sm btn-light" data-pop-close>' + esc(readOnly ? T('Close') : T('Cancel')) + '</button></div></form>',
                function (form) {
                    form.addEventListener('submit', function (event) {
                        event.preventDefault();
                        var values = [], error = null;
                        form.querySelectorAll('[data-comp]').forEach(function (input) {
                            var res = parseFor(null, input.value);
                            if (res.error && !error) error = compCode(+input.getAttribute('data-comp')) + ': ' + res.error;
                            values.push({ comp: +input.getAttribute('data-comp'), value: res.value });
                        });
                        if (error) { popError(form, error); return; }
                        change(function () {
                            values.forEach(function (x) {
                                var existing = core.findCell(core.findRow(doc, row.key), x.comp, col.grade);
                                if (!x.value && !existing) return;
                                if (existing && x.value && JSON.stringify(core.valueOf(existing)) === JSON.stringify(normalizeValue(x.value))) return;
                                core.setValue(doc, row.key, x.comp, col.grade, x.value);
                            });
                        });
                        closePop();
                        grid.focus({ preventScroll: true });
                    });
                });
        }

        function normalizeValue(v) {
            if (v.notApplicable) return { notApplicable: true };
            return { kind: v.kind, weekly: v.kind === core.FIXED ? v.weekly : null, min: v.kind === core.RANGE ? v.min : null, max: v.kind === core.RANGE ? v.max : null, annual: v.kind === core.ANNUAL ? v.annual : null };
        }

        // ---- reference totals

        function openReference(el) {
            var grade = +el.getAttribute('data-ref-grade');
            var comp = el.getAttribute('data-ref-comp') === '' ? null : +el.getAttribute('data-ref-comp');
            var area = el.getAttribute('data-ref-area') === '' ? null : +el.getAttribute('data-ref-area');
            var ref = core.findReference(doc, grade, comp, area);
            var value = ref ? core.formatInterval(ref.weekly != null ? ref.weekly : ref.min, ref.weekly != null ? ref.weekly : ref.max, sep) : '';
            var scope = T('Grade') + ' ' + gradeName(grade) + (comp != null ? ' · ' + compName(comp) : '') + (area != null ? ' · ' + areaName(area) : '');
            var ro = readOnly ? ' disabled' : '';
            openPop(el,
                '<form class="cu-ed-form" data-form="ref"><h3 class="cu-ed-pop__title">' + esc(area != null ? T('Reference of the area') : T('Reference total')) + '</h3>' +
                '<p class="cu-ed-pop__sub">' + esc(scope) + '</p>' +
                '<label class="form-label small w-100">' + esc(T('Weekly hours (e.g. 30 or 28-30)')) + '<input class="form-control form-control-sm" name="value" value="' + esc(value) + '" autocomplete="off"' + ro + '></label>' +
                '<label class="form-label small w-100">' + esc(T('Notes')) + '<input class="form-control form-control-sm" name="notes" maxlength="500" value="' + esc(ref && ref.notes || '') + '"' + ro + '></label>' +
                '<p class="small text-muted mb-2">' + esc(T('A reference is only compared with the hours entered; it is never added to the subjects.')) + '</p>' +
                '<div class="cu-ed-pop__err" hidden></div>' +
                '<div class="cu-ed-pop__actions">' + (readOnly ? '' : '<button type="submit" class="btn btn-sm btn-primary">' + esc(T('Apply')) + '</button>' +
                    (ref ? '<button type="button" class="btn btn-sm btn-outline-danger" data-ref-remove>' + esc(T('Remove')) + '</button>' : '')) +
                '<button type="button" class="btn btn-sm btn-light" data-pop-close>' + esc(readOnly ? T('Close') : T('Cancel')) + '</button></div></form>',
                function (form) {
                    var remove = form.querySelector('[data-ref-remove]');
                    if (remove) remove.addEventListener('click', function () {
                        change(function () { core.setReference(doc, grade, comp, area, null); });
                        closePop();
                    });
                    form.addEventListener('submit', function (event) {
                        event.preventDefault();
                        var p = core.parse(form.value.value), v = null;
                        if (p.empty) v = null;
                        else if (p.error || p.value.notApplicable || p.value.kind === core.ANNUAL) { popError(form, T('Enter weekly hours: a value or an interval (e.g. 30 or 28-30).')); return; }
                        else v = p.value.kind === core.FIXED ? { weekly: p.value.weekly } : { min: p.value.min, max: p.value.max };
                        change(function () {
                            core.setReference(doc, grade, comp, area, v);
                            var r2 = core.findReference(doc, grade, comp, area);
                            if (r2) r2.notes = form.notes.value.trim() || null;
                        });
                        closePop();
                    });
                });
        }

        // ------------------------------------------------------------ dialogs

        function openModal(title, body, buttons, setup, wide) {
            closePop();
            modal.hidden = false;
            modal.innerHTML = '<div class="cu-ed-modal__box' + (wide ? ' is-wide' : '') + '" role="dialog" aria-modal="true" aria-labelledby="cu-ed-modal-title">' +
                '<header class="cu-ed-modal__head"><h3 id="cu-ed-modal-title">' + esc(title) + '</h3>' +
                '<button type="button" class="btn-close" data-modal-close aria-label="' + esc(T('Close')) + '"></button></header>' +
                '<div class="cu-ed-modal__body">' + body + '</div>' +
                '<footer class="cu-ed-modal__foot">' + buttons.map(function (b, i) {
                    return '<button type="button" class="btn btn-sm ' + (b.cls || 'btn-light') + '" data-mb="' + i + '">' + esc(b.text) + '</button>';
                }).join('') + '</footer></div>';
            var box = modal.firstChild;
            box.addEventListener('click', function (event) {
                var b = event.target.closest('[data-mb]');
                if (!b) return;
                var def = buttons[+b.getAttribute('data-mb')];
                if (!def.run || def.run(box) !== false) closeModal();
            });
            if (setup) setup(box);
            var first = box.querySelector('[autofocus]') || box.querySelector('.cu-ed-modal__body input, .cu-ed-modal__body select') || box.querySelector('[data-mb]');
            if (first) first.focus();
            return box;
        }

        function closeModal() {
            if (modal.hidden) return;
            modal.hidden = true;
            modal.innerHTML = '';
            if (modal._resolve) { var r = modal._resolve; modal._resolve = null; r(false); }
            if (grid) grid.focus({ preventScroll: true });
        }

        function confirmDialog(text, okText, okCls) {
            return new Promise(function (resolve) {
                openModal(T('Confirmation'), '<p class="mb-0">' + esc(text) + '</p>', [
                    { text: okText || T('Continue'), cls: okCls || 'btn-primary', run: function () { modal._resolve = null; resolve(true); } },
                    { text: T('Cancel'), run: function () { modal._resolve = null; resolve(false); } }
                ]);
                modal._resolve = resolve;
            });
        }

        function showError(text, details) {
            openModal(T('The operation is not possible'),
                '<div class="alert alert-danger mb-0" role="alert">' + esc(text) +
                (details && details.length ? '<ul class="mb-0 mt-2">' + details.map(function (d) { return '<li>' + esc(d) + '</li>'; }).join('') + '</ul>' : '') + '</div>',
                [{ text: T('Close') }]);
        }

        // ---- add subject

        function addSubjectDialog(presetArea) {
            if (readOnly) return;
            if (presetArea === undefined) presetArea = sel && isCellRow(sel.r) ? vis[sel.r].row.areaId : doc.areas.length ? doc.areas[0] : null;
            if (presetArea === undefined) presetArea = null;
            var areas = view.areas.filter(function (a) { return a.isActive || doc.areas.indexOf(a.id) >= 0; });
            var inPlan = function (s) {
                return doc.rows.some(function (r) {
                    return isGlobal ? r.standardSubjectId === s.id
                        : r.subjectId === s.id || !r.subjectId && s.standardItemId && r.standardSubjectId === s.standardItemId;
                });
            };
            var subjects = view.subjects.filter(function (s) { return s.isActive; });
            var areaOptions = function (selected, withAll) {
                return (withAll ? opt('', T('All areas'), selected) : '') +
                    areas.map(function (a) { return opt(String(a.id), a.name + (doc.areas.indexOf(a.id) >= 0 ? '' : ' (' + T('not yet in the plan') + ')'), selected); }).join('') +
                    (withAll ? '' : opt('none', T('Without curricular area'), selected));
            };
            var body =
                '<div class="cu-ed-addbar">' +
                '<label class="form-label small">' + esc(T('Search by code or name')) + '<input type="search" class="form-control form-control-sm" data-q autofocus autocomplete="off"></label>' +
                '<label class="form-label small">' + esc(T('Used in the area')) + '<select class="form-select form-select-sm" data-af>' + areaOptions('', true) + '</select></label>' +
                '</div>' +
                '<div class="cu-ed-pick" role="group" aria-label="' + esc(isGlobal ? T('Standard subjects') : T('Subjects of the institution')) + '">' +
                subjects.map(function (s) {
                    var present = inPlan(s);
                    return '<label class="cu-ed-pick__item" data-text="' + esc(core.fold(s.code + ' ' + s.name + ' ' + (s.shortName || ''))) + '" data-areas="' + (s.usedInAreas || []).join(',') + '">' +
                        '<input type="checkbox" class="form-check-input" value="' + s.id + '">' +
                        '<span class="cu-ed-code">' + esc(s.code) + '</span><span>' + esc(s.name) + '</span>' +
                        (!isGlobal && !s.standardItemId ? '<span class="badge text-bg-light" title="' + esc(T('Not associated with a standard subject')) + '">' + esc(T('Not associated')) + '</span>' : '') +
                        (present ? '<span class="badge cu-ed-inplan">' + esc(T('already in the plan')) + '</span>' : '') + '</label>';
                }).join('') +
                '<p class="small text-muted m-2" data-none hidden>' + esc(T('No subject matches the search.')) + '</p>' +
                '</div>' +
                '<fieldset class="cu-ed-positions"><legend class="small fw-semibold">' + esc(T('Generic positions')) + '</legend>' +
                POSITIONS.map(function (p) {
                    return '<label class="form-check form-check-inline small"><input type="checkbox" class="form-check-input" data-pos="' + p + '"> ' + esc(T(POSITION_NAMES[p])) + '</label>';
                }).join('') +
                '<label class="form-label small w-100 mt-1">' + esc(T('Other position (label)')) + '<input class="form-control form-control-sm" data-custom maxlength="200" placeholder="' + esc(T('e.g. Optional subject 2')) + '"></label>' +
                '</fieldset>' +
                '<label class="form-label small w-100">' + esc(T('Destination area')) + '<select class="form-select form-select-sm" data-dest>' + areaOptions(presetArea == null ? 'none' : String(presetArea), false) + '</select></label>' +
                '<p class="small text-muted mb-0" data-count></p>';
            openModal(T('Add subject'), body, [
                {
                    text: T('Add'), cls: 'btn-primary', run: function (box) {
                        var ids = Array.prototype.map.call(box.querySelectorAll('.cu-ed-pick input:checked'), function (i) { return +i.value; });
                        var positions = Array.prototype.map.call(box.querySelectorAll('[data-pos]:checked'), function (i) { return i.getAttribute('data-pos'); });
                        var custom = box.querySelector('[data-custom]').value.trim();
                        if (!ids.length && !positions.length && !custom) { box.querySelector('[data-count]').textContent = T('Choose at least one subject or position.'); return false; }
                        var dest = box.querySelector('[data-dest]').value;
                        var areaId = dest === 'none' || dest === '' ? null : +dest;
                        var keys = [];
                        change(function () {
                            ensureAreaListed(areaId);
                            function add(row) {
                                row.key = nextKey();
                                row.areaId = areaId; row.order = 9999; row.cells = []; row.activityTypeId = null; row.notes = null;
                                doc.rows.push(row);
                                core.moveRow(doc, row.key, null, areaId);
                                keys.push(row.key);
                            }
                            ids.forEach(function (id) {
                                add(isGlobal ? { standardSubjectId: id, subjectId: null, label: null, positionCode: null, requirement: 1 }
                                    : { standardSubjectId: null, subjectId: id, label: null, positionCode: null, requirement: 1 });
                            });
                            positions.forEach(function (p) {
                                add({ standardSubjectId: null, subjectId: null, label: T(POSITION_NAMES[p]), positionCode: p, requirement: p === 'OPT' || p === 'OPTI' ? 2 : 1 });
                            });
                            if (custom) add({ standardSubjectId: null, subjectId: null, label: custom, positionCode: 'POS', requirement: 1 });
                            if (areaId != null) collapsedAreas[areaKey(areaId)] = false;
                        });
                        search = '';
                        var s = root.querySelector('[data-search]');
                        if (s) s.value = '';
                        render();
                        if (keys.length) selectRow(keys[0]);
                        announce(F('{0} rows were added.', keys.length));
                    }
                },
                { text: T('Cancel') }
            ], function (box) {
                var q = box.querySelector('[data-q]'), af = box.querySelector('[data-af]'), count = box.querySelector('[data-count]');
                function filter() {
                    var text = core.fold(q.value.trim()), area = af.value, shown = 0;
                    box.querySelectorAll('.cu-ed-pick__item').forEach(function (item) {
                        var ok = (!text || item.getAttribute('data-text').indexOf(text) >= 0) &&
                            (!area || item.getAttribute('data-areas').split(',').indexOf(area) >= 0);
                        item.hidden = !ok;
                        if (ok) shown++;
                    });
                    box.querySelector('[data-none]').hidden = shown > 0;
                }
                function updateCount() {
                    var n = box.querySelectorAll('.cu-ed-pick input:checked, [data-pos]:checked').length + (box.querySelector('[data-custom]').value.trim() ? 1 : 0);
                    count.textContent = n ? F('{0} selected.', n) : '';
                }
                q.addEventListener('input', filter);
                af.addEventListener('change', function () {
                    filter();
                    if (af.value) box.querySelector('[data-dest]').value = af.value;
                });
                box.addEventListener('change', updateCount);
                box.querySelector('[data-custom]').addEventListener('input', updateCount);
            }, true);
        }

        // ---- add area

        function addAreaDialog() {
            var shown = core.areaSequence(doc);
            var free = view.areas.filter(function (a) { return a.isActive && shown.indexOf(a.id) < 0; });
            if (!free.length) { toast(T('All the curricular areas are already in the plan.'), 'info'); return; }
            openModal(T('Add curricular area'),
                '<p class="small text-muted">' + esc(T('The order of the areas is kept in this plan only; the nomenclature does not change.')) + '</p>' +
                '<div class="cu-ed-pick">' + free.map(function (a) {
                    return '<label class="cu-ed-pick__item"><input type="checkbox" class="form-check-input" value="' + a.id + '"><span class="cu-ed-code">' + esc(a.code) + '</span><span>' + esc(a.name) + '</span></label>';
                }).join('') + '</div>',
                [{
                    text: T('Add'), cls: 'btn-primary', run: function (box) {
                        var ids = Array.prototype.map.call(box.querySelectorAll('input:checked'), function (i) { return +i.value; });
                        if (!ids.length) return false;
                        change(function () { normalizeAreas(); ids.forEach(function (id) { doc.areas.push(id); }); });
                    }
                }, { text: T('Cancel') }]);
        }

        // ---- grades of the plan

        function gradesDialog() {
            var all = Object.keys(view.gradeNames).map(Number).sort(function (a, b) { return a - b; });
            openModal(T('Configure grades'),
                '<p class="small text-muted">' + esc(T('The grades of the plan are the columns of the matrix. Removing a grade removes its hours and references.')) + '</p>' +
                '<div class="cu-ed-checks">' + all.map(function (g) {
                    return '<label class="form-check form-check-inline"><input type="checkbox" class="form-check-input" value="' + g + '"' + (doc.grades.indexOf(g) >= 0 ? ' checked' : '') + '> ' + esc(gradeName(g)) + '</label>';
                }).join('') + '</div><p class="small text-danger mb-0" data-err></p>',
                [{
                    text: T('Apply'), cls: 'btn-primary', run: function (box) {
                        var grades = Array.prototype.map.call(box.querySelectorAll('input:checked'), function (i) { return +i.value; }).sort(function (a, b) { return a - b; });
                        if (!grades.length) { box.querySelector('[data-err]').textContent = T('Choose at least one grade.'); return false; }
                        var removed = doc.grades.filter(function (g) { return grades.indexOf(g) < 0; });
                        var withValues = removed.filter(function (g) {
                            return doc.rows.some(function (r) { return r.cells.some(function (c) { return c.grade === g; }); }) || doc.references.some(function (x) { return x.grade === g; });
                        });
                        var apply = function () {
                            change(function () {
                                doc.grades = grades;
                                doc.rows.forEach(function (r) { r.cells = r.cells.filter(function (c) { return grades.indexOf(c.grade) >= 0; }); });
                                doc.references = doc.references.filter(function (x) { return grades.indexOf(x.grade) >= 0; });
                            });
                        };
                        if (withValues.length) {
                            closeModal();
                            confirmDialog(F('The hours and references of grade {0} will be removed. Continue?', withValues.map(gradeName).join(', ')), T('Remove'), 'btn-danger')
                                .then(function (ok) { if (ok) apply(); });
                            return false;
                        }
                        apply();
                    }
                }, { text: T('Cancel') }]);
        }

        // ---- components of the plan

        function componentsDialog() {
            var list = doc.components.slice();
            var used = function (k) { return doc.rows.some(function (r) { return r.cells.some(function (c) { return c.componentId === k; }); }); };
            var all = view.components.filter(function (c) { return c.isActive || list.indexOf(c.id) >= 0; }).map(function (c) { return c.id; });
            if (list.indexOf(0) >= 0 || used(0)) all.push(0);
            function draw(box) {
                var order = list.concat(all.filter(function (k) { return list.indexOf(k) < 0; }));
                box.querySelector('[data-list]').innerHTML = order.map(function (k) {
                    var on = list.indexOf(k) >= 0, i = list.indexOf(k);
                    return '<div class="cu-ed-comp">' +
                        '<label class="form-check mb-0"><input type="checkbox" class="form-check-input" data-k="' + k + '"' + (on ? ' checked' : '') + '> <abbr title="' + esc(compName(k)) + '">' + esc(compCode(k)) + '</abbr> ' + esc(compName(k)) + '</label>' +
                        (on ? '<span class="ms-auto"><button type="button" class="cu-ed-mini" data-up="' + k + '"' + (i === 0 ? ' disabled' : '') + ' aria-label="' + esc(T('Move up')) + '"><i class="bi bi-arrow-up" aria-hidden="true"></i></button>' +
                            '<button type="button" class="cu-ed-mini" data-down="' + k + '"' + (i === list.length - 1 ? ' disabled' : '') + ' aria-label="' + esc(T('Move down')) + '"><i class="bi bi-arrow-down" aria-hidden="true"></i></button></span>' : '') +
                        '</div>';
                }).join('');
            }
            openModal(T('Configure components'),
                '<p class="small text-muted">' + esc(T('The components of the plan are the columns of each grade, in this order. Removing a component removes its hours.')) + '</p>' +
                '<div data-list class="cu-ed-comps"></div><p class="small text-danger mb-0" data-err></p>',
                [{
                    text: T('Apply'), cls: 'btn-primary', run: function (box) {
                        if (!list.length) { box.querySelector('[data-err]').textContent = T('Choose at least one component.'); return false; }
                        var removed = doc.components.filter(function (k) { return list.indexOf(k) < 0 && used(k); });
                        var apply = function () {
                            change(function () {
                                doc.components = list.slice();
                                doc.rows.forEach(function (r) { r.cells = r.cells.filter(function (c) { return list.indexOf(c.componentId) >= 0; }); });
                                doc.references = doc.references.filter(function (x) { return x.componentId == null || list.indexOf(x.componentId) >= 0; });
                            });
                        };
                        if (removed.length) {
                            closeModal();
                            confirmDialog(F('The hours of the component {0} will be removed. Continue?', removed.map(compCode).join(', ')), T('Remove'), 'btn-danger')
                                .then(function (ok) { if (ok) apply(); });
                            return false;
                        }
                        apply();
                    }
                }, { text: T('Cancel') }], function (box) {
                    draw(box);
                    box.addEventListener('change', function (event) {
                        var k = event.target.getAttribute('data-k');
                        if (k == null) return;
                        k = +k;
                        if (event.target.checked) { if (list.indexOf(k) < 0) list.push(k); } else list = list.filter(function (x) { return x !== k; });
                        draw(box);
                    });
                    box.addEventListener('click', function (event) {
                        var up = event.target.closest('[data-up]'), down = event.target.closest('[data-down]');
                        var b = up || down;
                        if (!b) return;
                        var k = +(up ? up.getAttribute('data-up') : down.getAttribute('data-down')), i = list.indexOf(k), j = i + (up ? -1 : 1);
                        if (i < 0 || j < 0 || j >= list.length) return;
                        list.splice(i, 1);
                        list.splice(j, 0, k);
                        draw(box);
                    });
                });
        }

        // ---- properties of a row

        function rowDialog(key) {
            var row = core.findRow(doc, key);
            if (!row) return;
            var ro = readOnly ? ' disabled' : '';
            var sub = rowSubjectName(row);
            var areas = view.areas.filter(function (a) { return a.isActive || a.id === row.areaId; });
            openModal(T('Properties of the row'),
                (sub ? '<p class="small mb-2"><strong>' + esc(isGlobal ? T('Standard subject') : T('Subject')) + ':</strong> ' + esc(rowCode(row) + ' · ' + sub) + '</p>' : '') +
                '<label class="form-label small w-100">' + esc(T('Label in the plan')) + '<input class="form-control form-control-sm" data-f="label" maxlength="200" value="' + esc(row.label || '') + '" placeholder="' + esc(sub || '') + '"' + ro + '></label>' +
                '<label class="form-label small w-100">' + esc(T('Mandatory / optional')) + '<select class="form-select form-select-sm" data-f="requirement"' + ro + '>' +
                opt('1', T('Mandatory'), String(row.requirement || 1)) + opt('2', T('Optional (requirement)'), String(row.requirement || 1)) + '</select></label>' +
                '<label class="form-label small w-100">' + esc(T('Curricular area')) + '<select class="form-select form-select-sm" data-f="area"' + ro + '>' +
                areas.map(function (a) { return opt(String(a.id), a.name, String(row.areaId)); }).join('') + opt('null', T('Without curricular area'), String(row.areaId)) + '</select></label>' +
                '<label class="form-label small w-100">' + esc(T('Notes')) + '<textarea class="form-control form-control-sm" data-f="notes" rows="3" maxlength="1000"' + ro + '>' + esc(row.notes || '') + '</textarea></label>' +
                '<p class="small text-muted mb-0">' + esc(T('Duplicate subjects in the same area should be explained in the notes.')) + '</p>',
                readOnly ? [{ text: T('Close') }] : [{
                    text: T('Apply'), cls: 'btn-primary', run: function (box) {
                        var f = function (n) { return box.querySelector('[data-f="' + n + '"]').value; };
                        var label = f('label').trim(), area = f('area') === 'null' ? null : +f('area');
                        if (!label && !row.subjectId && !row.standardSubjectId) { return false; }
                        change(function () {
                            var r = core.findRow(doc, key);
                            r.label = label || null;
                            r.requirement = +f('requirement');
                            r.notes = f('notes').trim() || null;
                            if ((r.areaId == null ? null : r.areaId) !== area) { ensureAreaListed(area); core.moveRow(doc, key, null, area); }
                        });
                    }
                }, { text: T('Cancel') }]);
        }

        // ---- shortcuts

        function helpDialog() {
            var rows = [
                ['↑ ↓ ← →', T('Move; with Shift, extend the selection')],
                ['Tab / Shift+Tab', T('Next / previous cell')],
                ['Enter / Shift+Enter', T('Confirm and go down / up')],
                ['F2, ' + T('double click'), T('Edit the value of the cell')],
                [T('A digit'), T('Start typing a new value')],
                ['Esc', T('Cancel the editing')],
                ['Delete', T('Clear the selected cells')],
                ['Ctrl+Enter', T('Same value in the whole selection')],
                ['Ctrl+D / Ctrl+R', T('Fill down / fill right')],
                ['Ctrl+C / Ctrl+X / Ctrl+V', T('Copy / cut / paste (also from a spreadsheet)')],
                ['Ctrl+Z / Ctrl+Y', T('Undo / redo')],
                ['Alt+Enter', T('Properties of the cell')],
                ['Ctrl+S', T('Save')]
            ];
            openModal(T('Keyboard shortcuts'),
                '<table class="table table-sm small mb-2"><tbody>' + rows.map(function (r) { return '<tr><th scope="row" class="text-nowrap">' + esc(r[0]) + '</th><td>' + esc(r[1]) + '</td></tr>'; }).join('') + '</tbody></table>' +
                '<p class="small mb-1"><strong>' + esc(T('Values')) + ':</strong> ' + esc(T('2 or 0,5 (fixed) · 1-3 (interval) · 36/an (annual volume) · x (does not apply) · empty. An explicit 0 differs from an empty cell.')) + '</p>',
                [{ text: T('Close') }]);
        }

        // ------------------------------------------------------------ check of the plan

        function scheduleCheck() {
            if (checkTimer) clearTimeout(checkTimer);
            checkTimer = setTimeout(runCheck, 1200);
        }

        function runCheck(openPanel) {
            if (checkTimer) { clearTimeout(checkTimer); checkTimer = null; }
            var seq = ++checkSeq;
            return request(urls.check, doc).then(function (res) {
                if (seq !== checkSeq || !overlay.isConnected) return null;
                if (!res.ok) { if (openPanel) showError(res.data.error); return null; }
                issues = res.data.issues || [];
                counts = { errors: res.data.errors, warnings: res.data.warnings, infos: res.data.infos };
                issueMap = {};
                issues.forEach(function (i) {
                    var k = i.rowKey == null ? null : i.rowKey + '|' + (i.grade == null ? '' : i.grade) + '|' + (i.componentId == null ? '' : i.componentId);
                    if (k && (!issueMap[k] || issueMap[k] > i.severity)) issueMap[k] = i.severity;
                    if (i.rowKey != null) {
                        var rk = i.rowKey + '||';
                        if (!issueMap[rk] || issueMap[rk] > i.severity) issueMap[rk] = i.severity;
                    }
                });
                paintIssues();
                updateFooter();
                if (openPanel || !panel.hidden) drawPanel();
                return res.data;
            });
        }

        function paintIssues() {
            if (!table) return;
            table.querySelectorAll('.has-error, .has-warning').forEach(function (el) { el.classList.remove('has-error', 'has-warning'); });
            vis.forEach(function (v, r) {
                if (v.type !== 'row') return;
                var rowSev = issueMap[v.key + '||'];
                var th = table.querySelector('th[data-r="' + r + '"]');
                if (th && rowSev && rowSev < 3) th.classList.add(rowSev === 1 ? 'has-error' : 'has-warning');
                cols.forEach(function (col, c) {
                    var sev = null;
                    if (col.kind === 'cell') sev = issueMap[v.key + '|' + col.grade + '|' + col.comp] || issueMap[v.key + '|' + col.grade + '|'];
                    else doc.components.concat(['']).forEach(function (k) {
                        var s = issueMap[v.key + '|' + col.grade + '|' + k];
                        if (s && (!sev || s < sev)) sev = s;
                    });
                    if (sev && sev < 3 && cellEls[r][c]) cellEls[r][c].classList.add(sev === 1 ? 'has-error' : 'has-warning');
                });
            });
        }

        function drawPanel() {
            panel.hidden = false;
            root.classList.add('has-panel');
            var groups = [[1, T('Errors'), 'bi-x-octagon'], [2, T('Warnings'), 'bi-exclamation-triangle'], [3, T('Information'), 'bi-info-circle']];
            panel.innerHTML = '<header class="cu-ed-issues__head"><h3 id="cu-ed-issues-title">' + esc(T('Check of the plan')) + '</h3>' +
                '<button type="button" class="cu-ed-mini" data-act="recheck" title="' + esc(T('Check again')) + '" aria-label="' + esc(T('Check again')) + '"><i class="bi bi-arrow-repeat" aria-hidden="true"></i></button>' +
                '<button type="button" class="btn-close" data-act="panel-close" aria-label="' + esc(T('Close')) + '"></button></header>' +
                '<div class="cu-ed-issues__list">' +
                (issues.length ? '' : '<p class="small text-success m-2"><i class="bi bi-check2-circle" aria-hidden="true"></i> ' + esc(T('No problems found.')) + '</p>') +
                groups.map(function (g) {
                    var list = issues.map(function (x, i) { return { x: x, i: i }; }).filter(function (o) { return o.x.severity === g[0]; });
                    if (!list.length) return '';
                    return '<section class="cu-ed-issues__group sev-' + g[0] + '"><h4><i class="bi ' + g[2] + '" aria-hidden="true"></i> ' + esc(g[1]) + ' <span class="badge">' + list.length + '</span></h4><ul>' +
                        list.map(function (o) {
                            var place = o.x.rowKey != null || o.x.grade != null || o.x.areaId != null;
                            return '<li>' + (place ? '<button type="button" class="cu-ed-issue" data-issue="' + o.i + '">' + esc(o.x.text) + '</button>' : '<span class="cu-ed-issue">' + esc(o.x.text) + '</span>') + '</li>';
                        }).join('') + '</ul></section>';
                }).join('') + '</div>' +
                '<p class="cu-ed-issues__note">' + esc(T('The check helps to find mistakes; it does not certify the legal conformity of the plan. Compare it with the source document.')) + '</p>';
        }

        function closePanel() {
            panel.hidden = true;
            root.classList.remove('has-panel');
        }

        function goToIssue(issue) {
            var changed = false;
            if (issue.rowKey != null) {
                var row = core.findRow(doc, issue.rowKey);
                if (!row) return;
                if (collapsedAreas[areaKey(row.areaId)]) { collapsedAreas[areaKey(row.areaId)] = false; changed = true; }
                if (search && !matches(row)) { search = ''; root.querySelector('[data-search]').value = ''; changed = true; }
            } else if (issue.areaId != null && collapsedAreas[areaKey(issue.areaId)]) { collapsedAreas[areaKey(issue.areaId)] = false; changed = true; }
            if (issue.grade != null && mode === 'detailed' && collapsedGrades[issue.grade] && issue.componentId != null) { collapsedGrades[issue.grade] = false; changed = true; }
            if (changed) render();
            var el = null;
            if (issue.rowKey != null) {
                var r = -1;
                for (var i = 0; i < vis.length; i++) if (vis[i].type === 'row' && vis[i].key === issue.rowKey) { r = i; break; }
                if (r < 0) return;
                var c = -1;
                if (issue.grade != null) {
                    for (var j = 0; j < cols.length; j++) {
                        var col = cols[j];
                        if (col.grade !== issue.grade) continue;
                        if (col.kind === 'cell' && issue.componentId != null && col.comp === issue.componentId) { c = j; break; }
                        if (c < 0 && (col.kind === 'gtotal' || col.kind === 'cell')) c = j;
                    }
                }
                if (c >= 0) { select(r, c, false); el = cellEls[r][c]; }
                else { select(r, sel ? sel.c : 0, false); el = table.querySelector('th[data-r="' + r + '"]'); }
            } else if (issue.areaId != null) el = table.querySelector('tr[data-area="' + areaKey(issue.areaId) + '"] th');
            else if (issue.grade != null) el = table.querySelector('[data-grade-head="' + issue.grade + '"]');
            if (el) {
                if (issue.rowKey == null) el.scrollIntoView({ block: 'nearest', inline: 'nearest' });
                el.classList.remove('is-flash');
                void el.offsetWidth;
                el.classList.add('is-flash');
            }
            grid.focus({ preventScroll: true });
        }

        // ------------------------------------------------------------ footer and toolbar

        function dirtyCount() {
            var d = core.diff(saved, doc);
            return d.rows.length + d.deletedRows.length + d.positions.length + (d.grades ? 1 : 0) + (d.components ? 1 : 0) + (d.areas ? 1 : 0) + (d.references ? 1 : 0);
        }

        function isDirty() { return !readOnly && doc && !core.isEmptyDiff(core.diff(saved, doc)); }

        function updateFooter() {
            if (!foot) return;
            var n = readOnly ? 0 : dirtyCount();
            var chips = doc.grades.map(function (g) {
                var t = core.gradeTotal(doc, g), ref = core.findReference(doc, g, null, null), cmp = core.compare(t, ref);
                var text = (t.subjects || t.max ? core.formatInterval(t.min, t.max, sep) : '0') + ' h' + (t.annual ? ' + ' + t.annual + '/' + yr() : '');
                var title = F('Grade {0}: {1} weekly hours, {2} subjects', gradeName(g), core.formatInterval(t.min, t.max, sep) || '0', t.subjects) +
                    (ref ? '\n' + T('Reference') + ': ' + core.formatInterval(ref.weekly != null ? ref.weekly : ref.min, ref.weekly != null ? ref.weekly : ref.max, sep) : '') +
                    (t.undistributed ? '\n' + F('{0} hours not distributed on activities', H(t.undistributed)) : '');
                return '<span class="cu-ed-chip' + (cmp ? ' ref-' + cmp.status : '') + '" title="' + esc(title) + '"><b>' + esc(gradeName(g)) + '</b> ' + esc(text) + '</span>';
            }).join('');
            var c = counts;
            var info = view.info;
            foot.innerHTML =
                '<div class="cu-ed-foot__sum">' + chips + '</div>' +
                '<div class="cu-ed-foot__checks">' +
                (c ? '<button type="button" class="cu-ed-countbtn is-err' + (c.errors ? '' : ' is-zero') + '" data-act="panel">' + '<i class="bi bi-x-octagon" aria-hidden="true"></i> ' + esc(F('{0} errors', c.errors)) + '</button>' +
                    '<button type="button" class="cu-ed-countbtn is-warn' + (c.warnings ? '' : ' is-zero') + '" data-act="panel">' + '<i class="bi bi-exclamation-triangle" aria-hidden="true"></i> ' + esc(F('{0} warnings', c.warnings)) + '</button>'
                    : '<span class="small text-muted">' + esc(T('Checking…')) + '</span>') +
                '</div>' +
                (readOnly ? '<span class="cu-ed-dirty is-ro"><i class="bi bi-lock" aria-hidden="true"></i> ' + esc(info.status === 1 ? T('You can only view this draft.') : T('Published and archived versions are read only. Changes go into a new version.')) + '</span>'
                    : '<span class="cu-ed-dirty' + (n ? ' is-dirty' : '') + '" role="status">' + (n ? '<i class="bi bi-circle-fill" aria-hidden="true"></i> ' + esc(F('Unsaved changes ({0})', n)) : '<i class="bi bi-check2" aria-hidden="true"></i> ' + esc(T('All the changes are saved'))) + '</span>') +
                '<div class="cu-ed-foot__actions">' +
                (readOnly ? '' :
                    '<button type="button" class="btn btn-sm btn-light" data-act="revert"' + (n ? '' : ' disabled') + '><i class="bi bi-arrow-counterclockwise" aria-hidden="true"></i> ' + esc(T('Discard the changes')) + '</button>' +
                    '<button type="button" class="btn btn-sm btn-primary" data-act="save"' + (n && !busy ? '' : ' disabled') + ' title="Ctrl+S"><i class="bi bi-floppy" aria-hidden="true"></i> ' + esc(T('Save')) + '</button>') +
                (view.canPublish ? '<button type="button" class="btn btn-sm btn-success" data-act="publish"' + (busy ? ' disabled' : '') + '><i class="bi bi-send-check" aria-hidden="true"></i> ' + esc(T('Publish')) + '</button>' : '') +
                (view.canNewVersion ? '<button type="button" class="btn btn-sm btn-primary" data-act="new-version"' + (busy ? ' disabled' : '') + '><i class="bi bi-layers" aria-hidden="true"></i> ' + esc(T('Create a new version')) + '</button>' : '') +
                '</div>';
        }

        function updateToolbar() {
            root.querySelectorAll('[data-act="mode"]').forEach(function (b) {
                var on = b.getAttribute('data-mode') === mode;
                b.classList.toggle('active', on);
                b.setAttribute('aria-pressed', on);
            });
            var u = root.querySelector('[data-act="undo"]'), r = root.querySelector('[data-act="redo"]');
            if (u) u.disabled = !undo.canUndo();
            if (r) r.disabled = !undo.canRedo();
        }

        var toastTimer = null;
        function toast(text, kind) {
            var el = document.createElement('div');
            el.className = 'cu-ed-toast is-' + (kind || 'ok');
            el.textContent = text;
            toastBox.appendChild(el);
            announce(text);
            setTimeout(function () { el.classList.add('is-leaving'); }, 3200);
            setTimeout(function () { el.remove(); }, 3700);
        }

        function announce(text) {
            if (!live) return;
            live.textContent = '';
            if (toastTimer) clearTimeout(toastTimer);
            toastTimer = setTimeout(function () { live.textContent = text; }, 30);
        }

        // ------------------------------------------------------------ save, publish, versions

        function setBusy(on) {
            busy = on;
            root.classList.toggle('is-busy', on);
            updateFooter();
        }

        function save() {
            if (readOnly || busy) return Promise.resolve(false);
            if (editing && !commit(false)) return Promise.resolve(false);
            var changes = core.diff(saved, doc);
            if (core.isEmptyDiff(changes)) return Promise.resolve(true);
            setBusy(true);
            var keepTop = grid.scrollTop, keepLeft = grid.scrollLeft;
            return request(urls.save, changes).then(function (res) {
                setBusy(false);
                if (res.ok) {
                    var map = res.data.keyMap || {};
                    var newExpanded = {};
                    Object.keys(expanded).forEach(function (k) { if (expanded[k]) newExpanded[map[k] != null ? map[k] : k] = true; });
                    expanded = newExpanded;
                    saved = res.data.document;
                    doc = core.clone(saved);
                    undo.clear();
                    changedOutside = true;
                    render();
                    grid.scrollTop = keepTop;
                    grid.scrollLeft = keepLeft;
                    toast(T('The changes were saved.'), 'ok');
                    runCheck();
                    return true;
                }
                if (res.status === 409 && res.data.conflict) conflictDialog(res.data.error);
                else showError(res.data.error, res.data.details);
                return false;
            });
        }

        function conflictDialog(text) {
            openModal(T('The plan was changed meanwhile'),
                '<div class="alert alert-warning">' + esc(text || '') + '</div>' +
                '<p class="small mb-0">' + esc(T('Your changes were not saved, so nobody else\'s work was overwritten. Reload the plan to see the saved version (your unsaved changes are lost), or keep editing to note them first.')) + '</p>',
                [
                    { text: T('Reload the plan'), cls: 'btn-primary', run: function () { load(urls.data, true); } },
                    { text: T('Keep editing') }
                ]);
        }

        function revert() {
            if (!isDirty()) return;
            confirmDialog(T('Discard all the unsaved changes and return to the last saved version?'), T('Discard the changes'), 'btn-danger').then(function (ok) {
                if (!ok) return;
                cancelEdit();
                doc = core.clone(saved);
                undo.clear();
                afterChange();
                announce(T('The changes were discarded.'));
            });
        }

        function publish() {
            if (busy) return;
            var go = function () {
                setBusy(true);
                runCheck(false).then(function (data) {
                    setBusy(false);
                    if (!data) return;
                    if (data.errors > 0) {
                        drawPanel();
                        toast(F('Publishing is blocked by {0} errors. Correct them first.', data.errors), 'error');
                        return;
                    }
                    var text = data.warnings > 0 ? F('Publish this version with {0} warnings? Its content can no longer be changed; changes go into a new version.', data.warnings)
                        : T('Publish this version? Its content can no longer be changed; changes go into a new version.');
                    confirmDialog(text, T('Publish'), 'btn-success').then(function (ok) {
                        if (!ok) return;
                        setBusy(true);
                        request(urls.publish, {}).then(function (res) {
                            setBusy(false);
                            if (!res.ok) { showError(res.data.error, res.data.details); runCheck(); return; }
                            changedOutside = true;
                            load(urls.data, true).then(function () { toast(res.data.message || T('The template was published.'), 'ok'); });
                        });
                    });
                });
            };
            if (isDirty()) {
                confirmDialog(T('The unsaved changes are saved first. Continue?'), T('Save and publish')).then(function (ok) {
                    if (ok) save().then(function (done) { if (done) go(); });
                });
            } else go();
        }

        function newVersion() {
            if (busy) return;
            confirmDialog(T('Create a new draft version, a full copy of this one, and open it in the editor?'), T('Create a new version')).then(function (ok) {
                if (!ok) return;
                setBusy(true);
                request(view && urls.newVersion, {}).then(function (res) {
                    setBusy(false);
                    if (!res.ok) { showError(res.data.error, res.data.details); return; }
                    changedOutside = true;
                    movedTo = res.data.urls.details;
                    load(res.data.urls.data, false).then(function () { toast(res.data.message || '', 'ok'); });
                });
            });
        }

        // ------------------------------------------------------------ close

        function close() {
            if (editing && !commit(false)) cancelEdit();
            if (!isDirty()) { destroy(); return; }
            openModal(T('Unsaved changes'), '<p class="mb-0">' + esc(T('The plan has unsaved changes. What do you want to do?')) + '</p>', [
                { text: T('Save and close'), cls: 'btn-primary', run: function () { save().then(function (ok) { if (ok) destroy(); }); } },
                { text: T('Close without saving'), cls: 'btn-outline-danger', run: function () { destroy(); } },
                { text: T('Stay in the editor') }
            ]);
        }

        function destroy() {
            if (checkTimer) clearTimeout(checkTimer);
            document.removeEventListener('keydown', onKey, true);
            document.removeEventListener('copy', onCopyEvent);
            document.removeEventListener('cut', onCutEvent);
            document.removeEventListener('paste', onPaste);
            document.removeEventListener('mouseup', onMouseUp);
            window.removeEventListener('beforeunload', onBeforeUnload);
            window.removeEventListener('resize', onResize);
            overlay.remove();
            document.body.classList.remove('cu-ed-open');
            current = null;
            if (!changedOutside) { if (opener && opener.isConnected) opener.focus(); return; }
            var detail = document.getElementById('curriculum-detail');
            if (movedTo && detail) { window.location.assign(movedTo); return; }
            if (document.querySelector('[data-pt-live]')) document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: '' } }));
            else window.location.reload();
        }

        function onBeforeUnload(event) {
            if (isDirty()) { event.preventDefault(); event.returnValue = ''; }
        }

        function onResize() { if (table) stick(); }

        // ------------------------------------------------------------ events

        function onCopyEvent(e) { onCopy(e, false); }
        function onCutEvent(e) { if (!readOnly) onCopy(e, true); }
        function onMouseUp() { selecting = false; }

        function onKey(event) {
            if (!overlay.isConnected || !view) return;
            var k = event.key, ctrl = event.ctrlKey || event.metaKey;
            if (!modal.hidden) {
                if (k === 'Escape') { event.preventDefault(); closeModal(); }
                return;
            }
            if (!pop.hidden && k === 'Escape') { event.preventDefault(); closePop(); grid.focus({ preventScroll: true }); return; }
            if (ctrl && (k === 's' || k === 'S')) { event.preventDefault(); save(); return; }
            if (editing) return;
            if (!gridFocused()) {
                if (k === 'Escape' && !pop.hidden) closePop();
                return;
            }
            if (ctrl && !event.altKey) {
                var lower = k.toLowerCase();
                if (lower === 'z' && !event.shiftKey) { event.preventDefault(); doUndo(); return; }
                if (lower === 'y' || lower === 'z' && event.shiftKey) { event.preventDefault(); doRedo(); return; }
                if (lower === 'd') { event.preventDefault(); if (!readOnly) fill(true); return; }
                if (lower === 'r') { event.preventDefault(); if (!readOnly) fill(false); return; }
                if (lower === 'a') { event.preventDefault(); selectAll(); return; }
                if (k === 'Enter') { event.preventDefault(); applyToSelection(); return; }
                if (k === 'Home') { event.preventDefault(); var f = firstCellRow(); if (f >= 0) select(f, 0, event.shiftKey); return; }
                return;
            }
            switch (k) {
                case 'ArrowUp': event.preventDefault(); move(-1, 0, event.shiftKey); return;
                case 'ArrowDown': event.preventDefault(); move(1, 0, event.shiftKey); return;
                case 'ArrowLeft': event.preventDefault(); move(0, -1, event.shiftKey); return;
                case 'ArrowRight': event.preventDefault(); move(0, 1, event.shiftKey); return;
                case 'Tab': event.preventDefault(); move(0, event.shiftKey ? -1 : 1, false); return;
                case 'Enter':
                    event.preventDefault();
                    if (event.altKey) openProperties();
                    else move(event.shiftKey ? -1 : 1, 0, false);
                    return;
                case 'PageDown': event.preventDefault(); move(10, 0, event.shiftKey); return;
                case 'PageUp': event.preventDefault(); move(-10, 0, event.shiftKey); return;
                case 'Home': event.preventDefault(); if (sel) select(sel.r, 0, event.shiftKey); return;
                case 'End': event.preventDefault(); if (sel) select(sel.r, cols.length - 1, event.shiftKey); return;
                case 'F2': event.preventDefault(); startEdit(null); return;
                case 'Delete': case 'Backspace': event.preventDefault(); if (!readOnly) clearSelection(); return;
                case 'Escape':
                    if (sel && (sel.ar !== sel.r || sel.ac !== sel.c)) { event.preventDefault(); select(sel.r, sel.c, false); }
                    return;
            }
            if (k.length === 1 && !event.altKey && !readOnly) {
                event.preventDefault();
                startEdit(k);
            }
        }

        function selectAll() {
            var first = firstCellRow();
            if (first < 0) return;
            var last = first;
            for (var i = vis.length - 1; i >= 0; i--) if (isCellRow(i)) { last = i; break; }
            sel = { ar: first, ac: 0, r: last, c: cols.length - 1 };
            paintSelection();
        }

        function onAction(act, button) {
            switch (act) {
                case 'close': close(); break;
                case 'max': root.classList.toggle('is-max'); setTimeout(stick, 50); break;
                case 'help': helpDialog(); break;
                case 'add-subject': addSubjectDialog(); break;
                case 'add-area': addAreaDialog(); break;
                case 'grades': gradesDialog(); break;
                case 'components': componentsDialog(); break;
                case 'mode':
                    mode = button.getAttribute('data-mode');
                    try { window.localStorage.setItem(MODE_KEY, mode); } catch (e) { /* private mode */ }
                    cancelEdit();
                    render();
                    break;
                case 'expand':
                    collapsedAreas = {};
                    if (mode === 'detailed') collapsedGrades = {};
                    render();
                    break;
                case 'collapse':
                    core.areaSequence(doc).forEach(function (a) { collapsedAreas[areaKey(a)] = true; });
                    render();
                    break;
                case 'undo': doUndo(); break;
                case 'redo': doRedo(); break;
                case 'fill-right': fill(false); break;
                case 'fill-down': fill(true); break;
                case 'apply-all': applyToSelection(); break;
                case 'clear': clearSelection(); break;
                case 'check': runCheck(true).then(function () { drawPanel(); }); break;
                case 'recheck': runCheck(true); break;
                case 'panel': drawPanel(); break;
                case 'panel-close': closePanel(); break;
                case 'save': save(); break;
                case 'revert': revert(); break;
                case 'publish': publish(); break;
                case 'new-version': newVersion(); break;
            }
        }

        var bound = false;
        function bindGrid() {
            bindGridElement();
            if (bound) return;
            bound = true;
            root.addEventListener('click', function (event) {
                var t = event.target;
                if (t.closest('[data-pop-close]')) { closePop(); grid.focus({ preventScroll: true }); return; }
                if (t.closest('[data-modal-close]')) { closeModal(); return; }
                var b = t.closest('[data-act]');
                if (b && !b.disabled) { onAction(b.getAttribute('data-act'), b); return; }
                if (!pop.hidden && !pop.contains(t) && !(popAnchor && popAnchor.contains(t))) closePop();
                var x;
                if ((x = t.closest('[data-issue]'))) { goToIssue(issues[+x.getAttribute('data-issue')]); return; }
                if ((x = t.closest('[data-gear]'))) { event.stopPropagation(); openProperties(); return; }
                if ((x = t.closest('[data-area-toggle]'))) {
                    var key = x.getAttribute('data-area-toggle');
                    collapsedAreas[key] = !collapsedAreas[key];
                    render();
                    return;
                }
                if ((x = t.closest('[data-area-add]'))) { var a = x.getAttribute('data-area-add'); addSubjectDialog(a === 'none' ? null : +a); return; }
                if ((x = t.closest('[data-area-menu]'))) { var am = x.getAttribute('data-area-menu'); areaMenu(x, am === 'none' ? null : +am); return; }
                if ((x = t.closest('[data-row-menu]'))) { rowMenu(x, +x.getAttribute('data-row-menu')); return; }
                if ((x = t.closest('[data-act-toggle]'))) { toggleActivities(+x.getAttribute('data-act-toggle')); return; }
                if ((x = t.closest('[data-grade-toggle]'))) {
                    var g = +x.getAttribute('data-grade-toggle');
                    collapsedGrades[g] = !collapsedGrades[g];
                    render();
                    return;
                }
                if ((x = t.closest('[data-ref-grade]'))) { if (!readOnly || x.textContent.trim()) openReference(x); return; }
                if ((x = t.closest('tbody th[data-r]')) && !t.closest('button, .cu-ed-handle')) {
                    var r = +x.getAttribute('data-r');
                    if (isCellRow(r)) {
                        sel = { ar: r, ac: 0, r: r, c: cols.length - 1 };
                        paintSelection();
                        grid.focus({ preventScroll: true });
                    }
                }
            });
            document.addEventListener('keydown', onKey, true);
            document.addEventListener('copy', onCopyEvent);
            document.addEventListener('cut', onCutEvent);
            document.addEventListener('paste', onPaste);
            document.addEventListener('mouseup', onMouseUp);
            window.addEventListener('beforeunload', onBeforeUnload);
            window.addEventListener('resize', onResize);
        }

        /** Listeners of the elements drawn again by skeleton(). */
        function bindGridElement() {
            grid.addEventListener('mousedown', function (event) {
                var td = event.target.closest('tbody td[data-c]');
                if (!td || event.button !== 0 || event.target.closest('.cu-ed-input, [data-gear]')) return;
                if (editing && editing.td !== td && !commit(false)) cancelEdit();
                var r = +td.getAttribute('data-r'), c = +td.getAttribute('data-c');
                if (!isCellRow(r)) return;
                event.preventDefault();
                select(r, c, event.shiftKey);
                selecting = true;
                grid.focus({ preventScroll: true });
            });
            grid.addEventListener('mouseover', function (event) {
                if (!selecting) return;
                var td = event.target.closest('tbody td[data-c]');
                if (!td) return;
                var r = +td.getAttribute('data-r'), c = +td.getAttribute('data-c');
                if (isCellRow(r) && (r !== sel.r || c !== sel.c)) { sel.r = r; sel.c = c; paintSelection(); }
            });
            grid.addEventListener('click', function (event) {
                var td = event.target.closest('tbody td.is-multi[data-c]');
                if (!td || event.shiftKey || event.target.closest('[data-gear]')) return;
                var r = +td.getAttribute('data-r'), c = +td.getAttribute('data-c');
                if (sel && sel.ar === r && sel.ac === c && sel.r === r && sel.c === c && !target(r, c)) openDistribution(r, c);
            });
            grid.addEventListener('dblclick', function (event) {
                var td = event.target.closest('tbody td[data-c]');
                if (!td || event.target.closest('.cu-ed-input')) return;
                startEdit(null);
            });

            // Drag and drop of rows and areas (insertion at the place shown by the line).
            grid.addEventListener('dragstart', function (event) {
                var h = event.target.closest('[data-drag-row], [data-drag-area]');
                if (!h || readOnly) return;
                dragging = h.hasAttribute('data-drag-row') ? { type: 'row', key: +h.getAttribute('data-drag-row') } : { type: 'area', area: +h.getAttribute('data-drag-area') };
                event.dataTransfer.effectAllowed = 'move';
                event.dataTransfer.setData('text/plain', dragging.type);
                var tr = h.closest('tr');
                if (tr) tr.classList.add('is-dragging');
            });
            grid.addEventListener('dragover', function (event) {
                if (!dragging) return;
                var tr = event.target.closest('tbody tr');
                clearDrop();
                if (!tr) return;
                var drop = dropTarget(tr, event.clientY);
                if (!drop) return;
                event.preventDefault();
                event.dataTransfer.dropEffect = 'move';
                drop.tr.classList.add(drop.where === 'before' ? 'drop-before' : 'drop-after');
            });
            grid.addEventListener('dragleave', function (event) { if (!grid.contains(event.relatedTarget)) clearDrop(); });
            grid.addEventListener('drop', function (event) {
                if (!dragging) return;
                event.preventDefault();
                var tr = event.target.closest('tbody tr');
                var drop = tr && dropTarget(tr, event.clientY);
                var d = dragging;
                dragging = null;
                clearDrop();
                if (!drop) return;
                if (d.type === 'row') {
                    change(function () {
                        ensureAreaListed(drop.area);
                        core.moveRow(doc, d.key, drop.beforeKey, drop.area);
                    });
                } else {
                    change(function () {
                        normalizeAreas();
                        core.moveArea(doc, d.area, drop.beforeArea);
                    });
                }
            });
            grid.addEventListener('dragend', function () {
                dragging = null;
                clearDrop();
                table.querySelectorAll('.is-dragging').forEach(function (el) { el.classList.remove('is-dragging'); });
            });

            root.querySelector('[data-search]').addEventListener('input', function (event) {
                search = event.target.value.trim();
                render();
            });
        }

        function clearDrop() {
            table.querySelectorAll('.drop-before, .drop-after').forEach(function (el) { el.classList.remove('drop-before', 'drop-after'); });
        }

        /** Where a dragged row or area would be inserted, from the row under the pointer. */
        function dropTarget(tr, y) {
            var r = +tr.getAttribute('data-vr');
            var v = vis[r];
            if (!v) return null;
            var box = tr.getBoundingClientRect(), upper = y < box.top + box.height / 2;
            if (dragging.type === 'row') {
                if (v.type === 'area') {
                    var first = core.rowsOf(doc, v.area)[0];
                    return { tr: tr, where: 'after', area: v.area, beforeKey: first ? first.key : null };
                }
                var row = v.row;
                if (row.key === dragging.key) return null;
                if (v.type === 'act' || !upper) {
                    var list = core.rowsOf(doc, row.areaId), i = list.indexOf(row);
                    var next = list[i + 1];
                    if (next && next.key === dragging.key) next = list[i + 2];
                    // An expanded row: the line goes under its last activity.
                    var lastTr = tr;
                    while (lastTr.nextElementSibling && lastTr.nextElementSibling.classList.contains('cu-ed-act') && +lastTr.nextElementSibling.getAttribute('data-key') === row.key) lastTr = lastTr.nextElementSibling;
                    return { tr: lastTr, where: 'after', area: row.areaId == null ? null : row.areaId, beforeKey: next ? next.key : null };
                }
                return { tr: tr, where: 'before', area: row.areaId == null ? null : row.areaId, beforeKey: row.key };
            }
            if (v.type !== 'area' || v.area == null || v.area === dragging.area) return null;
            var seq = core.areaSequence(doc).filter(function (a) { return a != null; });
            if (upper) return { tr: tr, where: 'before', beforeArea: v.area };
            var j = seq.indexOf(v.area), nextArea = seq[j + 1];
            if (nextArea === dragging.area) nextArea = seq[j + 2];
            return { tr: tr, where: 'after', beforeArea: nextArea == null ? null : nextArea };
        }

        return { close: close };
    }
})();
