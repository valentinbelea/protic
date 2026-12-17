// ---------------------------------------------------------------------------
// Matrix editor of the curriculum templates – core without DOM (also run by
// the node tests in DocumentPortal.Tests/js). Works on the document of
// CurriculumEditorService (EditorDocument, camelCase):
//   { templateId, rowVersion, grades: [9, 10], components: [1, 5], areas: [2, 1],
//     rows: [{ key, areaId, standardSubjectId, subjectId, label, positionCode,
//              activityTypeId, requirement, notes, order,
//              cells: [{ componentId, grade, kind, notApplicable, weekly, min, max,
//                        annual, requirement, notes, methodNotes,
//                        activities: [{ activityTypeId, weekly }] }] }],
//     references: [{ grade, componentId, areaId, weekly, min, max, notes }] }
// Kinds: 1 fixed weekly, 2 weekly interval, 3 annual volume. The totals mirror
// CurriculumMatrix (C#): an interval counts by its minimum and its maximum, an
// annual volume only in the annual totals, never converted to weekly hours.
// ---------------------------------------------------------------------------
(function (root, factory) {
    'use strict';
    var core = factory();
    if (typeof module === 'object' && module.exports) module.exports = core;
    else root.CuEditorCore = core;
})(typeof self !== 'undefined' ? self : this, function () {
    'use strict';

    var FIXED = 1, RANGE = 2, ANNUAL = 3;
    var MAX_WEEKLY = 60, MAX_ANNUAL = 2000;

    function round(v) { return Math.round(v * 100) / 100; }
    function isNum(v) { return typeof v === 'number' && !isNaN(v); }
    function clone(o) { return o == null ? o : JSON.parse(JSON.stringify(o)); }

    // ---- values ------------------------------------------------------------

    function hours(v, sep) {
        if (!isNum(v)) return '';
        var t = String(round(v));
        return sep && sep !== '.' ? t.replace('.', sep) : t;
    }

    function readNumber(t) {
        if (!/^\d+(?:[.,]\d+)?$/.test(t)) return NaN;
        return round(parseFloat(t.replace(',', '.')));
    }

    /**
     * Reads what was typed in a cell: "2", "0,5" or "0.5" (fixed), "1-3" or "1–3"
     * (interval), "36/an" (annual volume), "x" or "—" (not applicable), "" (empty).
     * Returns { empty } | { value } | { error: 'negative' | 'invalid' | 'limit' }.
     */
    function parse(text) {
        var t = String(text == null ? '' : text).trim().toLowerCase().replace(/\s+/g, '');
        if (t === '') return { empty: true };
        if (t === 'x' || t === '—' || t === '-' || t === 'n/a' || t === 'na') return { value: { notApplicable: true } };
        if (/^-\d/.test(t) || /[-–]-\d/.test(t)) return { error: 'negative' };
        var m = /^(\d+)\/(an|a|y|yr|year)?$/.exec(t);
        if (m) {
            var a = parseInt(m[1], 10);
            return a > MAX_ANNUAL ? { error: 'limit' } : { value: { kind: ANNUAL, annual: a } };
        }
        m = /^(\d+(?:[.,]\d+)?)[-–](\d+(?:[.,]\d+)?)$/.exec(t);
        if (m) {
            var min = readNumber(m[1]), max = readNumber(m[2]);
            if (min > MAX_WEEKLY || max > MAX_WEEKLY) return { error: 'limit' };
            if (min > max) return { error: 'invalid' };
            return { value: { kind: RANGE, min: min, max: max } };
        }
        var w = readNumber(t);
        if (isNaN(w)) return { error: 'invalid' };
        if (w > MAX_WEEKLY) return { error: 'limit' };
        return { value: { kind: FIXED, weekly: w } };
    }

    /** Text of a cell: "2", "0,5", "1–3", "36/an", "—" (not applicable), "" (empty). */
    function format(c, sep, perYear) {
        if (!c) return '';
        if (c.notApplicable) return '—';
        if (c.kind === RANGE) {
            if (!isNum(c.min) && !isNum(c.max)) return '';
            return (isNum(c.min) ? hours(c.min, sep) : '…') + '–' + (isNum(c.max) ? hours(c.max, sep) : '…');
        }
        if (c.kind === ANNUAL) return isNum(c.annual) ? c.annual + '/' + (perYear || 'an') : '';
        return hours(c.weekly, sep);
    }

    /** Text of a reference or a total interval. */
    function formatInterval(min, max, sep) {
        if (!isNum(min) && !isNum(max)) return '';
        if (min === max || !isNum(max)) return hours(min, sep);
        if (!isNum(min)) return hours(max, sep);
        return hours(min, sep) + '–' + hours(max, sep);
    }

    // ---- totals (same rules as CurriculumMatrix) ---------------------------

    function weekly(c) {
        if (!c || c.notApplicable) return null;
        if (c.kind === RANGE) {
            if (!isNum(c.min) && !isNum(c.max)) return null;
            return { min: isNum(c.min) ? c.min : c.max, max: isNum(c.max) ? c.max : c.min };
        }
        if (c.kind === ANNUAL) return null;
        return isNum(c.weekly) ? { min: c.weekly, max: c.weekly } : null;
    }

    function activitiesSum(c) {
        return round((c && c.activities || []).reduce(function (s, a) { return s + (isNum(a.weekly) ? a.weekly : 0); }, 0));
    }

    function hasHours(c) {
        var w = weekly(c);
        return !!(w && w.max > 0 || c && !c.notApplicable && c.kind === ANNUAL && c.annual > 0);
    }

    function undistributed(c) {
        if (!c || c.notApplicable || c.kind === ANNUAL || c.kind === RANGE || !(c.weekly > 0)) return 0;
        return Math.max(0, round(c.weekly - activitiesSum(c)));
    }

    /** Total of the cells accepted by the filter: { min, max, annual, subjects, undistributed }. */
    function total(rows, filter) {
        var t = { min: 0, max: 0, annual: 0, subjects: 0, undistributed: 0 };
        rows.forEach(function (r) {
            var counted = false;
            r.cells.forEach(function (c) {
                if (!filter(c)) return;
                var w = weekly(c);
                if (w) { t.min += w.min; t.max += w.max; }
                if (!c.notApplicable && c.kind === ANNUAL && isNum(c.annual)) t.annual += c.annual;
                t.undistributed += undistributed(c);
                if (hasHours(c)) counted = true;
            });
            if (counted) t.subjects++;
        });
        t.min = round(t.min); t.max = round(t.max); t.undistributed = round(t.undistributed);
        return t;
    }

    function gradeTotal(doc, grade) { return total(doc.rows, function (c) { return c.grade === grade; }); }
    function componentTotal(doc, grade, comp) { return total(doc.rows, function (c) { return c.grade === grade && c.componentId === comp; }); }
    function areaTotal(doc, areaId, grade, comp) {
        return total(doc.rows.filter(function (r) { return (r.areaId || null) === (areaId || null); }),
            function (c) { return c.grade === grade && (comp == null || c.componentId === comp); });
    }
    function rowTotal(row, grade) { return total([row], function (c) { return c.grade === grade; }); }

    /** 'ok' (within), 'incomplete' (below), 'exceeded' (above), with the differences; null without a reference. */
    function compare(t, ref) {
        if (!ref) return null;
        var low = isNum(ref.weekly) ? ref.weekly : isNum(ref.min) ? ref.min : ref.max;
        var high = isNum(ref.weekly) ? ref.weekly : isNum(ref.max) ? ref.max : ref.min;
        if (!isNum(low) || !isNum(high)) return null;
        var status;
        if (t.min > high) status = 'exceeded';
        else if (t.max < low) status = 'incomplete';
        else if (t.min >= low && t.max <= high) status = 'ok';
        else status = t.min < low ? 'incomplete' : 'exceeded';
        return { status: status, diffMin: round(t.min - low), diffMax: round(t.max - high) };
    }

    function findReference(doc, grade, comp, areaId) {
        return doc.references.filter(function (r) {
            return r.grade === grade && (r.componentId == null ? null : r.componentId) === (comp == null ? null : comp)
                && (r.areaId == null ? null : r.areaId) === (areaId == null ? null : areaId);
        })[0] || null;
    }

    function setReference(doc, grade, comp, areaId, value) {
        var existing = findReference(doc, grade, comp, areaId);
        if (existing) doc.references.splice(doc.references.indexOf(existing), 1);
        if (!value) return;
        doc.references.push({
            grade: grade, componentId: comp == null ? null : comp, areaId: areaId == null ? null : areaId,
            weekly: isNum(value.weekly) ? value.weekly : null, min: isNum(value.min) ? value.min : null,
            max: isNum(value.max) ? value.max : null, notes: existing ? existing.notes : null
        });
    }

    // ---- document ----------------------------------------------------------

    function findRow(doc, key) {
        for (var i = 0; i < doc.rows.length; i++) if (doc.rows[i].key === key) return doc.rows[i];
        return null;
    }

    function findCell(row, comp, grade) {
        if (!row) return null;
        for (var i = 0; i < row.cells.length; i++) if (row.cells[i].componentId === comp && row.cells[i].grade === grade) return row.cells[i];
        return null;
    }

    function emptyCell(comp, grade) {
        return {
            componentId: comp, grade: grade, kind: FIXED, notApplicable: false, weekly: null, min: null, max: null, annual: null,
            requirement: null, notes: null, methodNotes: null, activities: []
        };
    }

    /** Value of a cell (what is copied): the kind and the numbers, without notes. */
    function valueOf(c) {
        if (!c) return null;
        if (c.notApplicable) return { notApplicable: true };
        return { kind: c.kind, weekly: c.weekly, min: c.min, max: c.max, annual: c.annual };
    }

    /**
     * Sets the value of a cell. null removes the cell (an empty cell is not kept). The notes and the
     * requirement of the cell are kept; the distribution on activities only while the value stays fixed.
     */
    function setValue(doc, key, comp, grade, value) {
        var row = findRow(doc, key);
        if (!row) return false;
        var c = findCell(row, comp, grade);
        if (!value) {
            if (c) row.cells.splice(row.cells.indexOf(c), 1);
            return true;
        }
        if (!c) { c = emptyCell(comp, grade); row.cells.push(c); }
        c.weekly = c.min = c.max = c.annual = null;
        if (value.notApplicable) {
            c.notApplicable = true;
            c.kind = FIXED;
            c.activities = [];
            return true;
        }
        c.notApplicable = false;
        c.kind = value.kind || FIXED;
        if (c.kind === FIXED) c.weekly = isNum(value.weekly) ? value.weekly : null;
        else if (c.kind === RANGE) { c.min = isNum(value.min) ? value.min : null; c.max = isNum(value.max) ? value.max : null; }
        else c.annual = isNum(value.annual) ? value.annual : null;
        if (c.kind !== FIXED) c.activities = [];
        return true;
    }

    /** Hours of an activity type in a cell; refused (false) when the cell has no fixed weekly value. */
    function setActivity(doc, key, comp, grade, typeId, value) {
        var c = findCell(findRow(doc, key), comp, grade);
        if (!c || c.notApplicable || c.kind !== FIXED || !isNum(c.weekly)) return value == null;
        c.activities = (c.activities || []).filter(function (a) { return a.activityTypeId !== typeId; });
        if (isNum(value)) {
            c.activities.push({ activityTypeId: typeId, weekly: round(value) });
            c.activities.sort(function (a, b) { return a.activityTypeId - b.activityTypeId; });
        }
        return true;
    }

    function activityValue(c, typeId) {
        var a = (c && c.activities || []).filter(function (x) { return x.activityTypeId === typeId; })[0];
        return a ? a.weekly : null;
    }

    // ---- operations on a selection -----------------------------------------
    // A target is { key, comp, grade } (a cell of a subject) or { key, comp, grade, activity }
    // (the hours of an activity type in that cell). The editor builds the targets of the
    // selected rectangle; cells that cannot be edited are not targets (null).

    function read(doc, t) {
        if (!t) return null;
        var c = findCell(findRow(doc, t.key), t.comp, t.grade);
        if (t.activity) return activityValue(c, t.activity);
        return valueOf(c);
    }

    function write(doc, t, value) {
        if (!t) return true;
        if (t.activity) return setActivity(doc, t.key, t.comp, t.grade, t.activity, isNum(value) ? value : value && isNum(value.weekly) ? value.weekly : null);
        if (typeof value === 'number') value = { kind: FIXED, weekly: value };
        return setValue(doc, t.key, t.comp, t.grade, value);
    }

    /** Same value in every target; returns the number of targets that refused it. */
    function applyAll(doc, targets, value) {
        var refused = 0;
        targets.forEach(function (t) { if (t && !write(doc, t, value)) refused++; });
        return refused;
    }

    function clearAll(doc, targets) { return applyAll(doc, targets, null); }

    /** Values of a rectangle of targets (rows × columns). */
    function copy(doc, grid) {
        return grid.map(function (line) { return line.map(function (t) { return clone(read(doc, t)); }); });
    }

    /** Pastes values into a rectangle of targets, repeating the copied block when the rectangle is larger. */
    function paste(doc, grid, clip) {
        if (!clip || !clip.length || !clip[0].length) return 0;
        var refused = 0;
        grid.forEach(function (line, i) {
            line.forEach(function (t, j) {
                if (t && !write(doc, t, clone(clip[i % clip.length][j % clip[0].length]))) refused++;
            });
        });
        return refused;
    }

    /** Fills each line of the rectangle to the right with its first value. */
    function fillRight(doc, grid) {
        var refused = 0;
        grid.forEach(function (line) {
            var source = clone(read(doc, line[0]));
            for (var j = 1; j < line.length; j++) if (line[j] && !write(doc, line[j], clone(source))) refused++;
        });
        return refused;
    }

    /** Fills each column of the rectangle downwards with the value of its first line. */
    function fillDown(doc, grid) {
        var refused = 0;
        if (!grid.length) return 0;
        for (var j = 0; j < grid[0].length; j++) {
            var source = clone(read(doc, grid[0][j]));
            for (var i = 1; i < grid.length; i++) if (grid[i][j] && !write(doc, grid[i][j], clone(source))) refused++;
        }
        return refused;
    }

    // ---- order of rows and areas ------------------------------------------

    function areaKey(a) { return a == null ? null : a; }

    /** Rows of an area, in order. */
    function rowsOf(doc, areaId) {
        return doc.rows.filter(function (r) { return areaKey(r.areaId) === areaKey(areaId); })
            .sort(function (a, b) { return a.order - b.order || a.key - b.key; });
    }

    /** Areas shown, in order: the areas of the plan, then the rows without area (null) when there are any. */
    function areaSequence(doc) {
        var list = doc.areas.slice();
        doc.rows.forEach(function (r) { if (r.areaId != null && list.indexOf(r.areaId) < 0) list.push(r.areaId); });
        if (doc.rows.some(function (r) { return r.areaId == null; })) list.push(null);
        return list;
    }

    /** All rows in the order shown: by area, then by order within the area. */
    function orderedRows(doc) {
        var out = [];
        areaSequence(doc).forEach(function (a) { rowsOf(doc, a).forEach(function (r) { out.push(r); }); });
        return out;
    }

    /** Order numbers 10, 20, … following the areas and the rows of each area. */
    function renumber(doc) {
        orderedRows(doc).forEach(function (r, i) { r.order = Math.min((i + 1) * 10, 9999); });
    }

    /**
     * Inserts a row at the place of another row (before it), or at the end of the area when beforeKey is null.
     * The rows in between shift: it is an insertion, not an exchange of two places.
     */
    function moveRow(doc, key, beforeKey, areaId) {
        var row = findRow(doc, key);
        if (!row || key === beforeKey) return false;
        var target = areaKey(areaId);
        var list = orderedRows(doc).filter(function (r) { return r !== row; });
        row.areaId = target;
        var index = -1, i;
        if (beforeKey != null) {
            for (i = 0; i < list.length; i++) if (list[i].key === beforeKey) { index = i; break; }
        }
        if (index < 0) {
            for (i = 0; i < list.length; i++) if (areaKey(list[i].areaId) === target) index = i + 1;
            if (index < 0) {
                // Empty area: after the rows of the areas shown before it.
                var seq = areaSequence(doc), pos = seq.indexOf(target);
                index = list.filter(function (r) { return seq.indexOf(areaKey(r.areaId)) < pos; }).length;
            }
        }
        list.splice(index, 0, row);
        list.forEach(function (r, n) { r.order = Math.min((n + 1) * 10, 9999); });
        return true;
    }

    /** Inserts an area of the plan before another area (or at the end). */
    function moveArea(doc, areaId, beforeAreaId) {
        var i = doc.areas.indexOf(areaId);
        if (i < 0 || areaId === beforeAreaId) return false;
        doc.areas.splice(i, 1);
        var j = beforeAreaId == null ? doc.areas.length : doc.areas.indexOf(beforeAreaId);
        doc.areas.splice(j < 0 ? doc.areas.length : j, 0, areaId);
        renumber(doc);
        return true;
    }

    // ---- undo / redo --------------------------------------------------------

    /** Snapshots of the document: push() before each change; undo()/redo() return the state to show. */
    function History(limit) {
        this.limit = limit || 200;
        this.past = [];
        this.future = [];
    }
    History.prototype.push = function (doc) {
        this.past.push(JSON.stringify(doc));
        if (this.past.length > this.limit) this.past.shift();
        this.future = [];
    };
    History.prototype.undo = function (current) {
        if (!this.past.length) return null;
        this.future.push(JSON.stringify(current));
        return JSON.parse(this.past.pop());
    };
    History.prototype.redo = function (current) {
        if (!this.future.length) return null;
        this.past.push(JSON.stringify(current));
        return JSON.parse(this.future.pop());
    };
    History.prototype.canUndo = function () { return this.past.length > 0; };
    History.prototype.canRedo = function () { return this.future.length > 0; };
    History.prototype.clear = function () { this.past = []; this.future = []; };

    // ---- changes to save ---------------------------------------------------

    function normCell(c) {
        return {
            componentId: c.componentId, grade: c.grade, kind: c.notApplicable ? FIXED : c.kind || FIXED, notApplicable: !!c.notApplicable,
            weekly: isNum(c.weekly) ? c.weekly : null, min: isNum(c.min) ? c.min : null, max: isNum(c.max) ? c.max : null,
            annual: isNum(c.annual) ? c.annual : null, requirement: c.requirement || null, notes: c.notes || null, methodNotes: c.methodNotes || null,
            activities: (c.activities || []).map(function (a) { return { activityTypeId: a.activityTypeId, weekly: a.weekly }; })
                .sort(function (a, b) { return a.activityTypeId - b.activityTypeId; })
        };
    }

    /** Content of a row without its place (area, order). */
    function rowContent(r) {
        return JSON.stringify({
            standardSubjectId: r.standardSubjectId || null, subjectId: r.subjectId || null, label: r.label || null,
            positionCode: r.positionCode || null, activityTypeId: r.activityTypeId || null, requirement: r.requirement || 1, notes: r.notes || null,
            cells: r.cells.map(normCell).sort(function (a, b) { return a.componentId - b.componentId || a.grade - b.grade; })
        });
    }

    function cellChanged(savedRow, row, comp, grade) {
        var a = findCell(savedRow, comp, grade), b = findCell(row, comp, grade);
        if (!a && !b) return false;
        if (!a || !b) return true;
        return JSON.stringify(normCell(a)) !== JSON.stringify(normCell(b));
    }

    function sameList(a, b) { return JSON.stringify(a || []) === JSON.stringify(b || []); }

    function normRefs(refs) {
        return JSON.stringify((refs || []).map(function (r) {
            return [r.grade, r.componentId == null ? null : r.componentId, r.areaId == null ? null : r.areaId,
                isNum(r.weekly) ? r.weekly : null, isNum(r.min) ? r.min : null, isNum(r.max) ? r.max : null, r.notes || null];
        }).sort(function (a, b) { return JSON.stringify(a) < JSON.stringify(b) ? -1 : 1; }));
    }

    /** What changed since the saved document (EditorChanges): only the changed rows, the lists only when they changed. */
    function diff(saved, doc) {
        var changes = { rowVersion: saved.rowVersion, rows: [], deletedRows: [], positions: [] };
        doc.rows.forEach(function (r) {
            var s = r.key > 0 ? findRow(saved, r.key) : null;
            if (!s || rowContent(s) !== rowContent(r)) changes.rows.push(clone(r));
            else if (areaKey(s.areaId) !== areaKey(r.areaId) || s.order !== r.order) changes.positions.push({ key: r.key, areaId: areaKey(r.areaId), order: r.order });
        });
        saved.rows.forEach(function (r) { if (!findRow(doc, r.key)) changes.deletedRows.push(r.key); });
        if (!sameList(saved.grades, doc.grades)) changes.grades = doc.grades.slice();
        if (!sameList(saved.components, doc.components)) changes.components = doc.components.slice();
        if (!sameList(saved.areas, doc.areas)) changes.areas = doc.areas.slice();
        if (normRefs(saved.references) !== normRefs(doc.references)) changes.references = clone(doc.references);
        return changes;
    }

    function isEmptyDiff(changes) {
        return !changes.rows.length && !changes.deletedRows.length && !changes.positions.length
            && !changes.grades && !changes.components && !changes.areas && !changes.references;
    }

    /** Text without diacritics and case, for the search. */
    function fold(text) {
        return String(text || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
    }

    return {
        FIXED: FIXED, RANGE: RANGE, ANNUAL: ANNUAL, MAX_WEEKLY: MAX_WEEKLY, MAX_ANNUAL: MAX_ANNUAL,
        round: round, clone: clone, hours: hours, parse: parse, format: format, formatInterval: formatInterval,
        weekly: weekly, hasHours: hasHours, undistributed: undistributed, activitiesSum: activitiesSum,
        total: total, gradeTotal: gradeTotal, componentTotal: componentTotal, areaTotal: areaTotal, rowTotal: rowTotal,
        compare: compare, findReference: findReference, setReference: setReference,
        findRow: findRow, findCell: findCell, emptyCell: emptyCell, valueOf: valueOf, setValue: setValue,
        setActivity: setActivity, activityValue: activityValue,
        read: read, write: write, applyAll: applyAll, clearAll: clearAll, copy: copy, paste: paste, fillRight: fillRight, fillDown: fillDown,
        rowsOf: rowsOf, areaSequence: areaSequence, renumber: renumber, moveRow: moveRow, moveArea: moveArea,
        History: History, diff: diff, isEmptyDiff: isEmptyDiff, cellChanged: cellChanged, rowContent: rowContent, fold: fold
    };
});
