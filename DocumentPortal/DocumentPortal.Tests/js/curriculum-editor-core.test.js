// Tests of the core of the curriculum matrix editor (stage 4.1.2), without browser or dependencies:
//   node --test DocumentPortal/DocumentPortal.Tests/js/*.test.js
// Fictitious data only.
'use strict';
const test = require('node:test');
const assert = require('node:assert/strict');
const path = require('node:path');
const core = require(path.join(__dirname, '..', '..', 'DocumentPortal', 'wwwroot', 'js', 'curriculum-editor-core.js'));

const TC = 1, CS = 5, AREA_A = 1, AREA_B = 2;

function doc() {
    return {
        templateId: 1, rowVersion: 'AAA=', grades: [5, 6, 7, 8], components: [TC, CS], areas: [AREA_A, AREA_B],
        rows: [
            { key: 1, areaId: AREA_A, label: 'Disciplina A', requirement: 1, order: 10, cells: [] },
            { key: 2, areaId: AREA_A, label: 'Disciplina B', requirement: 1, order: 20, cells: [] },
            { key: 3, areaId: AREA_B, label: 'Disciplina C', requirement: 1, order: 30, cells: [] },
            { key: 4, areaId: AREA_B, label: 'Disciplina D', requirement: 1, order: 40, cells: [] }
        ],
        references: []
    };
}

const t = (key, grade, comp = TC, activity) => (activity ? { key, comp, grade, activity } : { key, comp, grade });
const weeklyOf = (d, key, grade, comp = TC) => {
    const c = core.findCell(core.findRow(d, key), comp, grade);
    return c ? core.format(c, ',') : '';
};

test('typed values: decimal comma or point, intervals, annual volume, not applicable, refusals', () => {
    assert.deepEqual(core.parse('0,5'), { value: { kind: core.FIXED, weekly: 0.5 } });
    assert.deepEqual(core.parse(' 0.5 '), { value: { kind: core.FIXED, weekly: 0.5 } });
    assert.deepEqual(core.parse('0'), { value: { kind: core.FIXED, weekly: 0 } });
    assert.deepEqual(core.parse('1-3'), { value: { kind: core.RANGE, min: 1, max: 3 } });
    assert.deepEqual(core.parse('1–3'), { value: { kind: core.RANGE, min: 1, max: 3 } });
    assert.deepEqual(core.parse('36/an'), { value: { kind: core.ANNUAL, annual: 36 } });
    assert.deepEqual(core.parse('x'), { value: { notApplicable: true } });
    assert.deepEqual(core.parse(''), { empty: true });
    assert.equal(core.parse('-2').error, 'negative');
    assert.equal(core.parse('3-1').error, 'invalid');
    assert.equal(core.parse('61').error, 'limit');
    assert.equal(core.parse('abc').error, 'invalid');
    assert.equal(core.format({ kind: core.FIXED, weekly: 0.5 }, ','), '0,5');
    assert.equal(core.format({ kind: core.FIXED, weekly: 0.5 }, '.'), '0.5');
    assert.equal(core.format({ kind: core.RANGE, min: 1, max: 3 }, ','), '1–3');
    assert.equal(core.format({ kind: core.ANNUAL, annual: 36 }, ',', 'an'), '36/an');
    assert.equal(core.format({ notApplicable: true }, ','), '—');
});

test('fractional hours, intervals and annual volumes give separate minimum, maximum and annual totals', () => {
    const d = doc();
    core.setValue(d, 1, TC, 5, { kind: core.FIXED, weekly: 0.5 });
    core.setValue(d, 1, CS, 5, { kind: core.FIXED, weekly: 1.5 });
    core.setValue(d, 2, TC, 5, { kind: core.RANGE, min: 1, max: 3 });
    core.setValue(d, 3, TC, 5, { kind: core.ANNUAL, annual: 36 });
    core.setValue(d, 4, TC, 5, { notApplicable: true });
    core.setValue(d, 4, CS, 5, { kind: core.FIXED, weekly: 0 });
    const g = core.gradeTotal(d, 5);
    assert.equal(g.min, 3);   // 0.5 + 1.5 + 1
    assert.equal(g.max, 5);   // 0.5 + 1.5 + 3
    assert.equal(g.annual, 36);
    assert.equal(g.subjects, 3); // the explicit 0 and the cell that does not apply count no subject
    assert.equal(core.componentTotal(d, 5, CS).min, 1.5);
    assert.equal(core.areaTotal(d, AREA_A, 5).max, 5);
    // Ten times 0.1 is exactly 1 (no floating point drift).
    const many = doc();
    for (let i = 0; i < 10; i++) many.rows.push({ key: 10 + i, areaId: null, label: 'x' + i, order: 100 + i, cells: [] });
    for (let i = 0; i < 10; i++) core.setValue(many, 10 + i, TC, 6, { kind: core.FIXED, weekly: 0.1 });
    assert.equal(core.gradeTotal(many, 6).min, 1);
    // References: within, below, above.
    assert.equal(core.compare({ min: 28, max: 28 }, { weekly: 30 }).status, 'incomplete');
    assert.equal(core.compare({ min: 28, max: 28 }, { weekly: 30 }).diffMin, -2);
    assert.equal(core.compare({ min: 30, max: 30 }, { weekly: 30 }).status, 'ok');
    assert.equal(core.compare({ min: 31, max: 31 }, { min: 28, max: 30 }).status, 'exceeded');
    assert.equal(core.compare({ min: 29, max: 30 }, { min: 28, max: 30 }).status, 'ok');
});

test('distribution on activities: checked against the cell, never added to it', () => {
    const d = doc();
    core.setValue(d, 1, TC, 5, { kind: core.FIXED, weekly: 3 });
    assert.ok(core.setActivity(d, 1, TC, 5, 1, 1));
    assert.ok(core.setActivity(d, 1, TC, 5, 2, 2));
    assert.equal(core.gradeTotal(d, 5).min, 3);         // the subject keeps 3 hours
    assert.equal(core.gradeTotal(d, 5).undistributed, 0);
    core.setActivity(d, 1, TC, 5, 2, 1);
    assert.equal(core.gradeTotal(d, 5).undistributed, 1);
    // An interval or an empty cell cannot be distributed; a new kind drops the distribution.
    core.setValue(d, 2, TC, 5, { kind: core.RANGE, min: 1, max: 2 });
    assert.equal(core.setActivity(d, 2, TC, 5, 1, 1), false);
    assert.equal(core.setActivity(d, 3, TC, 5, 1, 1), false);
    core.setValue(d, 1, TC, 5, { kind: core.ANNUAL, annual: 30 });
    assert.deepEqual(core.findCell(core.findRow(d, 1), TC, 5).activities, []);
});

test('selection: one value for all, fill right, fill down, clear, copy and paste', () => {
    const d = doc();
    // 4 hours of subject A in grade V, extended to VIII in one action.
    core.setValue(d, 1, TC, 5, { kind: core.FIXED, weekly: 4 });
    core.fillRight(d, [[t(1, 5), t(1, 6), t(1, 7), t(1, 8)]]);
    assert.deepEqual([5, 6, 7, 8].map((g) => weeklyOf(d, 1, g)), ['4', '4', '4', '4']);
    // Fill down: the first line of the rectangle.
    core.setValue(d, 2, TC, 5, { kind: core.RANGE, min: 1, max: 2 });
    core.fillDown(d, [[t(2, 5), t(2, 6)], [t(3, 5), t(3, 6)], [t(4, 5), t(4, 6)]]);
    assert.deepEqual([3, 4].map((k) => weeklyOf(d, k, 5)), ['1–2', '1–2']);
    assert.deepEqual([3, 4].map((k) => weeklyOf(d, k, 6)), ['', '']); // the empty source empties
    // Same value for the whole selection; cells that cannot be edited (null) are skipped.
    core.applyAll(d, [t(3, 7), null, t(4, 7)], core.parse('0,5').value);
    assert.deepEqual([3, 4].map((k) => weeklyOf(d, k, 7)), ['0,5', '0,5']);
    // Copy a 2×2 block and paste it repeated over a 2×4 rectangle.
    const clip = core.copy(d, [[t(1, 5), t(1, 6)], [t(2, 5), t(2, 6)]]);
    core.paste(d, [[t(3, 5), t(3, 6), t(3, 7), t(3, 8)], [t(4, 5), t(4, 6), t(4, 7), t(4, 8)]], clip);
    assert.deepEqual([5, 6, 7, 8].map((g) => weeklyOf(d, 3, g)), ['4', '4', '4', '4']);
    assert.deepEqual([5, 6, 7, 8].map((g) => weeklyOf(d, 4, g)), ['1–2', '', '1–2', '']);
    // Clear the selection: the cells are removed (an empty cell is not kept).
    core.clearAll(d, [t(4, 5), t(4, 7)]);
    assert.equal(core.findRow(d, 4).cells.length, 0);
    // Activities of a selection: refused where the subject has no fixed value.
    core.setValue(d, 1, CS, 5, { kind: core.FIXED, weekly: 2 });
    assert.equal(core.applyAll(d, [t(1, 5, CS, 2), t(2, 5, TC, 2)], 1), 1);
    assert.equal(core.activityValue(core.findCell(core.findRow(d, 1), CS, 5), 2), 1);
});

test('undo and redo restore every state, a new change clears the redo', () => {
    const d0 = doc();
    const h = new core.History(50);
    let d = core.clone(d0);
    h.push(d); core.setValue(d, 1, TC, 5, { kind: core.FIXED, weekly: 4 });
    h.push(d); core.fillRight(d, [[t(1, 5), t(1, 6), t(1, 7)]]);
    h.push(d); core.clearAll(d, [t(1, 6)]);
    assert.equal(weeklyOf(d, 1, 6), '');
    d = h.undo(d);
    assert.equal(weeklyOf(d, 1, 6), '4');
    d = h.undo(d);
    assert.equal(weeklyOf(d, 1, 6), '');
    assert.equal(weeklyOf(d, 1, 5), '4');
    d = h.redo(d);
    assert.equal(weeklyOf(d, 1, 7), '4');
    d = h.undo(d); d = h.undo(d);
    assert.deepEqual(d, d0);
    assert.equal(h.undo(d), null);
    d = h.redo(d);
    h.push(d); core.setValue(d, 2, TC, 5, { kind: core.FIXED, weekly: 1 });
    assert.equal(h.canRedo(), false);
    // The limit drops the oldest states.
    const small = new core.History(2);
    small.push({ n: 1 }); small.push({ n: 2 }); small.push({ n: 3 });
    assert.deepEqual(small.undo({ n: 4 }), { n: 3 });
    assert.deepEqual(small.undo({ n: 3 }), { n: 2 });
    assert.equal(small.undo({ n: 2 }), null);
});

test('drag and drop inserts at the destination (no exchange) and can change the area', () => {
    const d = doc();
    core.moveRow(d, 4, 1, AREA_A); // D before A, into area A
    assert.deepEqual(core.rowsOf(d, AREA_A).map((r) => r.key), [4, 1, 2]);
    assert.deepEqual(core.rowsOf(d, AREA_B).map((r) => r.key), [3]);
    core.moveRow(d, 4, null, AREA_A); // to the end of A
    assert.deepEqual(core.rowsOf(d, AREA_A).map((r) => r.key), [1, 2, 4]);
    core.moveRow(d, 1, null, null); // without area
    assert.deepEqual(core.areaSequence(d), [AREA_A, AREA_B, null]);
    core.moveArea(d, AREA_B, AREA_A);
    assert.deepEqual(d.areas, [AREA_B, AREA_A]);
    assert.deepEqual(core.rowsOf(d, AREA_B).map((r) => r.order), [10]);
});

test('the changes to save contain only what changed', () => {
    const saved = doc();
    const d = core.clone(saved);
    assert.ok(core.isEmptyDiff(core.diff(saved, d)));
    core.setValue(d, 2, TC, 5, { kind: core.FIXED, weekly: 2 });
    core.moveRow(d, 3, null, AREA_B); // C after D: two rows only move
    d.rows.push({ key: -1, areaId: AREA_A, label: 'Limba modernă 1', positionCode: 'LM1', requirement: 1, order: 999, cells: [] });
    d.rows = d.rows.filter((r) => r.key !== 1);
    core.setReference(d, 5, null, null, { weekly: 30 });
    const changes = core.diff(saved, d);
    assert.deepEqual(changes.rows.map((r) => r.key).sort(), [-1, 2]);
    assert.deepEqual(changes.deletedRows, [1]);
    assert.deepEqual(changes.positions.map((p) => p.key).sort(), [3, 4]);
    assert.equal(changes.grades, undefined);
    assert.equal(changes.references.length, 1);
    assert.ok(core.cellChanged(core.findRow(saved, 2), core.findRow(d, 2), TC, 5));
    assert.ok(!core.cellChanged(core.findRow(saved, 2), core.findRow(d, 2), TC, 6));
});
