// ---------------------------------------------------------------------------
// Time slot calculation used by the shift dialog, the timeline and the table
// editor. Same rules as Services/Shifts/TimeSlotMath.cs (the server checks every
// saved program):
//   - lesson 1 starts at the start time; a lesson ends after the lesson duration;
//   - the next lesson starts after the break that follows it (a special break
//     replaces the usual one); no break follows the last lesson;
//   - manually edited slots are fixed points: they keep their times and the
//     following lessons continue after them.
// Times are minutes since midnight. A program is
//   { start, lesson, brk, count, specials: { afterLessonNo: minutes } }.
// ---------------------------------------------------------------------------
(function (root) {
    'use strict';

    var LAST_MINUTE = 23 * 60 + 59;
    var MAX_LESSONS = 14;

    function pad(n) { return (n < 10 ? '0' : '') + n; }

    function fmt(m) {
        m = ((m % 1440) + 1440) % 1440;
        return pad(Math.floor(m / 60)) + ':' + pad(m % 60);
    }

    function parse(text) {
        var match = /^(\d{1,2}):(\d{2})$/.exec((text || '').trim());
        if (!match) return null;
        var h = +match[1], m = +match[2];
        return h > 23 || m > 59 ? null : h * 60 + m;
    }

    function breakAfter(p, n) {
        return Object.prototype.hasOwnProperty.call(p.specials || {}, n) ? p.specials[n] : p.brk;
    }

    /** { slots: [{ n, s, e, m }], conflicts: [...], dropped: [...] } */
    function generate(p, fixed) {
        fixed = fixed || {};
        var slots = [], conflicts = [], cursor = p.start, previous = null;
        for (var n = 1; n <= p.count; n++) {
            var f = fixed[n];
            var slot = f ? { n: n, s: f[0], e: f[1], m: true } : { n: n, s: cursor, e: cursor + p.lesson, m: false };
            if (previous && slot.s < previous.e) {
                conflicts.push({ kind: 'overlap', n: n, s: slot.s, e: slot.e, manual: slot.m, on: previous.n, os: previous.s, oe: previous.e, omanual: previous.m });
            }
            if (slot.e > LAST_MINUTE) conflicts.push({ kind: 'midnight', n: n, s: slot.s, e: slot.e, manual: slot.m });
            slots.push(slot);
            previous = slot;
            cursor = slot.e + breakAfter(p, n);
        }
        var dropped = Object.keys(fixed).map(Number).filter(function (k) { return k > p.count; }).sort(function (a, b) { return a - b; });
        return { slots: slots, conflicts: conflicts, dropped: dropped };
    }

    /** Fixed points that reproduce existing slots: the manual ones and every slot not where the parameters put it. */
    function fixedPoints(p, slots) {
        var result = {}, cursor = p.start;
        slots.slice().sort(function (a, b) { return a.n - b.n; }).forEach(function (s) {
            if (s.n > p.count) return;
            if (s.m || s.s !== cursor || s.e !== cursor + p.lesson) result[s.n] = [s.s, s.e];
            cursor = s.e + breakAfter(p, s.n);
        });
        return result;
    }

    function mode(values, fallback) {
        if (!values.length) return fallback;
        var counts = {}, best = values[0];
        values.forEach(function (v) { counts[v] = (counts[v] || 0) + 1; });
        values.forEach(function (v) { if (counts[v] > counts[best]) best = v; });
        return best;
    }

    /** Parameters of a custom day read back from its slots. */
    function derive(slots, fallback) {
        var ordered = slots.slice().sort(function (a, b) { return a.n - b.n; });
        if (!ordered.length) return clone(fallback);
        var lesson = mode(ordered.map(function (s) { return s.e - s.s; }), fallback.lesson);
        var gaps = [];
        for (var i = 1; i < ordered.length; i++) gaps.push({ n: ordered[i - 1].n, gap: ordered[i].s - ordered[i - 1].e });
        var brk = mode(gaps.map(function (g) { return g.gap; }).filter(function (g) { return g >= 0; }), fallback.brk);
        var specials = {};
        gaps.forEach(function (g) { if (g.gap !== brk && g.gap >= 0) specials[g.n] = g.gap; });
        return { start: ordered[0].s, lesson: lesson, brk: brk, count: ordered.length, specials: specials };
    }

    function totals(slots) {
        var ordered = slots.slice().sort(function (a, b) { return a.n - b.n; });
        if (!ordered.length) return { lessons: 0, breaks: 0, span: 0, start: null, end: null };
        var lessons = 0, breaks = 0, start = ordered[0].s, end = ordered[0].e;
        ordered.forEach(function (s, i) {
            lessons += s.e - s.s;
            if (i > 0) breaks += Math.max(0, s.s - ordered[i - 1].e);
            start = Math.min(start, s.s);
            end = Math.max(end, s.e);
        });
        return { lessons: lessons, breaks: breaks, span: end - start, start: start, end: end };
    }

    function overlap(a, b) { return Math.max(0, Math.min(a.e, b.e) - Math.max(a.s, b.s)); }

    function clone(p) {
        var specials = {};
        Object.keys(p.specials || {}).forEach(function (k) { specials[k] = p.specials[k]; });
        return { start: p.start, lesson: p.lesson, brk: p.brk, count: p.count, specials: specials };
    }

    var api = {
        LAST_MINUTE: LAST_MINUTE, MAX_LESSONS: MAX_LESSONS, fmt: fmt, parse: parse, breakAfter: breakAfter, generate: generate,
        fixedPoints: fixedPoints, derive: derive, totals: totals, overlap: overlap, clone: clone
    };
    if (typeof module !== 'undefined' && module.exports) module.exports = api;
    else root.ptShiftEngine = api;
})(this);
