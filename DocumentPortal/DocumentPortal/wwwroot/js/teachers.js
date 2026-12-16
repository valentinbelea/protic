// ---------------------------------------------------------------------------
// Timetable › Teachers: year picker, teacher × subject matrix, norms grid, the
// teacher dialog (code proposal, account prefill, subjects) and the copy dialog.
// The server renders everything and applies the rules; this script edits the
// cells, keeps track of the changed rows and posts them as JSON.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var root = document.querySelector('[data-pt-live]');
    var dirty = {};            // row key -> true (matrix or grid, whichever is shown)
    var initialized = null;    // editor element the state belongs to

    function editor() { return root && root.querySelector('[data-pt-tsm], [data-pt-norms]'); }
    function label(el, name) { return el.getAttribute('data-l-' + name) || ''; }
    function isDirty() { return Object.keys(dirty).length > 0; }
    function token(el) { return el.querySelector('input[name="__RequestVerificationToken"]').value; }

    function postJson(el, url, body) {
        return fetch(url, {
            method: 'POST',
            credentials: 'same-origin',
            headers: {
                'Content-Type': 'application/json',
                'X-Requested-With': 'XMLHttpRequest',
                'RequestVerificationToken': token(el)
            },
            body: JSON.stringify(body)
        }).then(function (r) {
            var type = r.headers.get('Content-Type') || '';
            if (type.indexOf('application/json') === -1) throw new Error(r.status);
            return r.json();
        });
    }

    function updateToolbar(prefix) {
        var el = editor();
        if (!el) return;
        var count = Object.keys(dirty).length;
        var box = el.querySelector('[data-' + prefix + '-dirty]');
        if (box) {
            box.hidden = count === 0;
            el.querySelector('[data-' + prefix + '-dirty-count]').textContent = count;
        }
        el.querySelectorAll('[data-' + prefix + '-save], [data-' + prefix + '-discard]').forEach(function (b) { b.disabled = count === 0; });
    }

    function persist(params) {
        var url = new URL(window.location.href);
        Object.keys(params).forEach(function (key) {
            if (params[key]) url.searchParams.set(key, params[key]); else url.searchParams.delete(key);
        });
        history.replaceState(null, '', url.toString());
        root.dataset.src = root.dataset.src.split('?')[0] + url.search;
    }

    function showErrors(el, prefix, data, describe) {
        var box = el.querySelector('[data-' + prefix + '-errors]');
        box.innerHTML = '';
        var title = document.createElement('div');
        title.textContent = data.error;
        box.appendChild(title);
        var list = document.createElement('ul');
        list.className = 'mb-0';
        Object.keys(data.rows || {}).forEach(function (key) {
            var tr = el.querySelector('tbody tr[data-row="' + key + '"]');
            if (!tr) return;
            tr.classList.add('is-error');
            tr.hidden = false;
            describe(tr, data.rows[key]).forEach(function (text) {
                var item = document.createElement('li');
                item.textContent = text;
                list.appendChild(item);
            });
        });
        box.appendChild(list);
        box.hidden = false;
        box.scrollIntoView({ block: 'nearest' });
    }

    function rowName(tr) { return tr.getAttribute('data-name') || tr.querySelector('th').innerText.split('\n')[0].trim(); }

    // ---- teacher × subject matrix ------------------------------------------------

    var icons = { 1: 'bi-check-lg', 2: 'bi-star-fill' };

    function paintCell(td, state) {
        var el = editor();
        td.setAttribute('data-state', state);
        var cell = td.querySelector('.pt-tcell');
        cell.className = 'pt-tcell pt-tcell--' + state;
        var text = label(el, 'state' + state);
        var title = cell.title.split(':')[0] + ': ' + text;
        cell.title = title;
        cell.innerHTML = (state > 0 ? '<i class="bi ' + icons[state] + '" aria-hidden="true"></i>' : '') + '<span class="visually-hidden"></span>';
        cell.querySelector('.visually-hidden').textContent = title;
        td.classList.toggle('is-changed', String(state) !== td.getAttribute('data-initial'));
    }

    function matrixTotals() {
        var el = editor();
        el.querySelectorAll('tbody tr[data-row]').forEach(function (tr) {
            tr.querySelector('[data-row-total]').textContent = tr.querySelectorAll('td[data-state="1"], td[data-state="2"]').length;
        });
        el.querySelectorAll('tfoot td[data-col-total]').forEach(function (td) {
            var col = td.getAttribute('data-col');
            var count = el.querySelectorAll('tbody td[data-col="' + col + '"][data-state="1"], tbody td[data-col="' + col + '"][data-state="2"]').length;
            td.textContent = count;
            td.classList.toggle('is-nobody', count === 0);
        });
    }

    function cycle(td) {
        var tr = td.closest('tr');
        var state = (parseInt(td.getAttribute('data-state'), 10) + 1) % 3;
        // A new association with an inactive subject is not possible: skip "associated".
        if (state === 1 && td.getAttribute('data-subject-active') === 'false' && td.getAttribute('data-initial') === '0') state = 0;
        if (state === 2) {
            // One primary per teacher: the previous one becomes "associated".
            tr.querySelectorAll('td[data-state="2"]').forEach(function (other) { if (other !== td) paintCell(other, 1); });
        }
        paintCell(td, state);
        dirty[tr.getAttribute('data-row')] = true;
        tr.classList.add('is-dirty');
        tr.classList.remove('is-error');
        matrixTotals();
        updateToolbar('tsm');
    }

    function matrixFilters(push) {
        var el = editor();
        var teacher = (el.querySelector('[data-tsm-teacher]').value || '').trim().toLowerCase();
        var subject = (el.querySelector('[data-tsm-subject]').value || '').trim().toLowerCase();
        var activeOnly = el.querySelector('[data-tsm-active]').checked;
        el.querySelectorAll('tbody tr[data-row]').forEach(function (tr) {
            tr.hidden = (teacher !== '' && tr.getAttribute('data-search').indexOf(teacher) === -1)
                || (activeOnly && tr.getAttribute('data-active') !== 'true' && !dirty[tr.getAttribute('data-row')]);
        });
        var hiddenCols = {};
        el.querySelectorAll('thead th[data-col]').forEach(function (th) {
            var hide = subject !== '' && th.getAttribute('data-search').indexOf(subject) === -1;
            th.hidden = hide;
            if (hide) hiddenCols[th.getAttribute('data-col')] = true;
        });
        el.querySelectorAll('tbody td[data-col], tfoot td[data-col]').forEach(function (td) { td.hidden = !!hiddenCols[td.getAttribute('data-col')]; });
        if (push) persist({ teacher: teacher, subject: subject, inactive: activeOnly ? '' : '1' });
    }

    function matrixSave() {
        var el = editor();
        var button = el.querySelector('[data-tsm-save]');
        var errors = el.querySelector('[data-tsm-errors]');
        var columns = Array.prototype.map.call(el.querySelectorAll('thead th[data-col]'), function (th) { return parseInt(th.getAttribute('data-col'), 10); });
        var rows = Object.keys(dirty).map(function (key) {
            var tr = el.querySelector('tbody tr[data-row="' + key + '"]');
            var associated = [], primary = null;
            tr.querySelectorAll('td[data-col]').forEach(function (td) {
                var state = td.getAttribute('data-state');
                var id = parseInt(td.getAttribute('data-col'), 10);
                if (state !== '0') associated.push(id);
                if (state === '2') primary = id;
            });
            return { teacherInstitutionId: parseInt(key, 10), subjectIds: columns, associated: associated, primarySubjectId: primary };
        });
        button.disabled = true;
        errors.hidden = true;
        postJson(el, el.getAttribute('data-save'), { rows: rows })
            .then(function (data) {
                if (data.error) {
                    showErrors(el, 'tsm', data, function (tr, message) { return [rowName(tr) + ': ' + message]; });
                    button.disabled = false;
                    return;
                }
                dirty = {};
                document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: data.message } }));
            })
            .catch(function () {
                button.disabled = false;
                errors.textContent = label(el, 'saved-error');
                errors.hidden = false;
            });
    }

    function highlight(td, on) {
        var el = editor();
        var col = td.getAttribute('data-col');
        td.closest('tr').classList.toggle('is-hover', on);
        el.querySelectorAll('[data-col="' + col + '"]').forEach(function (cell) { cell.classList.toggle('is-hover', on); });
    }

    // ---- norms grid ----------------------------------------------------------------

    var normFields = ['EmploymentType', 'TeachingNormHours', 'MaxWeeklyHours', 'MinDailyHours', 'MaxDailyHours',
        'MaxGapsPerDay', 'MaxGapsPerWeek', 'DesiredFreeDays', 'IsActive', 'Notes'];

    function fieldValue(input) {
        if (input.type === 'checkbox') return input.checked;
        return input.value === '' ? null : input.value;
    }

    function rememberInitial(el) {
        el.querySelectorAll('tbody [data-field]').forEach(function (input) {
            input.setAttribute('data-initial', input.type === 'checkbox' ? String(input.checked) : input.value);
        });
    }

    function markNormRow(tr) {
        var changed = false;
        tr.querySelectorAll('[data-field]').forEach(function (input) {
            var now = input.type === 'checkbox' ? String(input.checked) : input.value;
            var cellChanged = now !== input.getAttribute('data-initial');
            var td = input.closest('td');
            if (td && input.type !== 'hidden') td.classList.toggle('is-changed', cellChanged);
            changed = changed || cellChanged;
        });
        var key = tr.getAttribute('data-row');
        if (changed) dirty[key] = true; else delete dirty[key];
        tr.classList.toggle('is-dirty', changed);
        updateToolbar('norms');
    }

    function normsTotal() {
        var el = editor();
        var total = 0;
        el.querySelectorAll('tbody tr[data-row]').forEach(function (tr) {
            if (tr.getAttribute('data-active') !== 'true' || !tr.querySelector('[data-field="IsActive"]').checked) return;
            var value = parseFloat(tr.querySelector('[data-field="TeachingNormHours"]').value);
            if (!isNaN(value)) total += value;
        });
        var cell = el.querySelector('[data-norms-total]');
        if (cell) cell.textContent = total.toLocaleString(document.documentElement.lang || undefined, { maximumFractionDigits: 1 });
    }

    function normsFilters(push) {
        var el = editor();
        var term = (el.querySelector('[data-norms-filter]').value || '').trim().toLowerCase();
        var activeOnly = el.querySelector('[data-norms-active]').checked;
        el.querySelectorAll('tbody tr[data-row]').forEach(function (tr) {
            tr.hidden = (term !== '' && tr.getAttribute('data-search').indexOf(term) === -1)
                || (activeOnly && tr.getAttribute('data-active') !== 'true' && !dirty[tr.getAttribute('data-row')]);
        });
        if (push) persist({ teacher: term, inactive: activeOnly ? '' : '1' });
    }

    function selectedRows(el) {
        return Array.prototype.filter.call(el.querySelectorAll('tbody tr[data-row]'), function (tr) {
            var box = tr.querySelector('[data-norms-select]');
            return box && box.checked && !tr.hidden;
        });
    }

    function syncCheckAll(el) {
        var all = el.querySelector('[data-norms-checkall]');
        if (!all) return;
        var boxes = Array.prototype.filter.call(el.querySelectorAll('[data-norms-select]'), function (b) { return !b.closest('tr').hidden; });
        var checked = boxes.filter(function (b) { return b.checked; }).length;
        all.checked = checked > 0 && checked === boxes.length;
        all.indeterminate = checked > 0 && checked < boxes.length;
    }

    function bulkPreview() {
        var el = editor();
        var message = el.querySelector('[data-bulk-message]');
        var rows = selectedRows(el);
        var fields = Array.prototype.filter.call(el.querySelectorAll('[data-bulk-use]'), function (b) { return b.checked; })
            .map(function (b) { return b.getAttribute('data-bulk-use'); });
        message.className = 'small ms-2 text-danger';
        if (rows.length === 0) { message.textContent = label(el, 'none-selected'); return; }
        if (fields.length === 0) { message.textContent = label(el, 'no-field'); return; }
        rows.forEach(function (tr) {
            fields.forEach(function (name) {
                var source = el.querySelector('[data-bulk-value="' + name + '"]');
                var target = tr.querySelector('[data-field="' + name + '"]');
                if (target.type === 'checkbox') target.checked = source.value === 'true'; else target.value = source.value;
            });
            markNormRow(tr);
        });
        normsTotal();
        message.className = 'small ms-2 text-success';
        message.textContent = label(el, 'previewed');
    }

    function normsSave() {
        var el = editor();
        var button = el.querySelector('[data-norms-save]');
        var errors = el.querySelector('[data-norms-errors]');
        el.querySelectorAll('.is-invalid').forEach(function (i) { i.classList.remove('is-invalid'); i.removeAttribute('title'); });
        var rows = Object.keys(dirty).map(function (key) {
            var tr = el.querySelector('tbody tr[data-row="' + key + '"]');
            var row = { teacherInstitutionId: parseInt(key, 10), rowVersion: tr.getAttribute('data-version') || null };
            normFields.forEach(function (name) {
                var input = tr.querySelector('[data-field="' + name + '"]');
                var value = fieldValue(input);
                if (name === 'IsActive') row.isActive = value;
                else if (name === 'Notes') row.notes = value;
                else row[name.charAt(0).toLowerCase() + name.slice(1)] = value === null ? null : Number(value);
            });
            return row;
        });
        button.disabled = true;
        errors.hidden = true;
        postJson(el, el.getAttribute('data-save'), { schoolYearId: parseInt(el.getAttribute('data-year'), 10), rows: rows })
            .then(function (data) {
                if (data.error) {
                    showErrors(el, 'norms', data, function (tr, fields) {
                        return Object.keys(fields).map(function (field) {
                            var input = field && tr.querySelector('[data-field="' + field + '"]');
                            if (input) { input.classList.add('is-invalid'); input.title = fields[field]; }
                            return rowName(tr) + ': ' + fields[field];
                        });
                    });
                    button.disabled = false;
                    return;
                }
                dirty = {};
                document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: { message: data.message } }));
            })
            .catch(function () {
                button.disabled = false;
                errors.textContent = label(el, 'saved-error');
                errors.hidden = false;
            });
    }

    // ---- wiring of the tab content ------------------------------------------------------

    function init() {
        var el = editor();
        if (!el || el === initialized) return;
        initialized = el;
        dirty = {};
        var params = new URL(window.location.href).searchParams;
        if (el.matches('[data-pt-tsm]')) {
            if (params.get('teacher')) el.querySelector('[data-tsm-teacher]').value = params.get('teacher');
            if (params.get('subject')) el.querySelector('[data-tsm-subject]').value = params.get('subject');
            if (params.get('inactive')) el.querySelector('[data-tsm-active]').checked = false;
            matrixFilters(false);
            updateToolbar('tsm');
        } else {
            if (params.get('teacher')) el.querySelector('[data-norms-filter]').value = params.get('teacher');
            if (params.get('inactive')) el.querySelector('[data-norms-active]').checked = false;
            rememberInitial(el);
            normsFilters(false);
            updateToolbar('norms');
        }
    }

    if (root) {
        new MutationObserver(init).observe(root, { childList: true });
        init();

        root.addEventListener('click', function (event) {
            var el = editor();
            if (!el) return;
            if (el.matches('[data-pt-tsm]')) {
                var cell = event.target.closest('button.pt-tcell');
                if (cell && el.getAttribute('data-can-edit') === 'true') { cycle(cell.closest('td')); return; }
                if (event.target.closest('[data-tsm-save]')) { matrixSave(); return; }
            } else {
                if (event.target.closest('[data-norms-save]')) { normsSave(); return; }
                if (event.target.closest('[data-bulk-preview]')) { bulkPreview(); return; }
            }
            if (event.target.closest('[data-tsm-discard], [data-norms-discard]')) {
                dirty = {};
                document.dispatchEvent(new CustomEvent('pt:live-changed', { detail: {} }));
            }
        });

        root.addEventListener('input', function (event) {
            var el = editor();
            if (!el) return;
            var t = event.target;
            if (t.matches('[data-tsm-teacher], [data-tsm-subject], [data-tsm-active]')) matrixFilters(true);
            else if (t.matches('[data-norms-filter], [data-norms-active]')) { normsFilters(true); syncCheckAll(el); }
            else if (t.matches('tbody [data-field]')) { markNormRow(t.closest('tr')); normsTotal(); }
            else if (t.matches('[data-bulk-value]')) {
                // Entering a value ticks its field in the bulk panel.
                var use = el.querySelector('[data-bulk-use="' + t.getAttribute('data-bulk-value') + '"]');
                if (use) use.checked = true;
            }
        });
        root.addEventListener('change', function (event) {
            var el = editor();
            if (!el || !el.matches('[data-pt-norms]')) return;
            var t = event.target;
            if (t.matches('tbody [data-field]')) { markNormRow(t.closest('tr')); normsTotal(); }
            if (t.matches('[data-norms-checkall]')) {
                el.querySelectorAll('tbody tr[data-row]').forEach(function (tr) {
                    var box = tr.querySelector('[data-norms-select]');
                    if (box && !tr.hidden) box.checked = t.checked;
                });
            }
            if (t.matches('[data-norms-select], [data-norms-checkall]')) syncCheckAll(el);
        });

        root.addEventListener('mouseover', function (event) {
            var td = event.target.closest('.pt-tsm__table td[data-col]');
            if (td) highlight(td, true);
        });
        root.addEventListener('mouseout', function (event) {
            var td = event.target.closest('.pt-tsm__table td[data-col]');
            if (td) highlight(td, false);
        });

        // Leaving with unsaved changes: tabs, links of the page, reload.
        document.addEventListener('click', function (event) {
            if (!isDirty()) return;
            var link = event.target.closest('[data-pt-live-tab], [data-pt-live-reset], a[href]:not([href^="#"])');
            if (!link) return;
            var el = editor();
            if (!el || !window.confirm(label(el, 'leave'))) {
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

    // ---- school year picker: keeps the tab and the filters ---------------------------------

    document.addEventListener('change', function (event) {
        var select = event.target.closest('[data-tt-yearpicker] select[name="year"]');
        if (!select) return;
        var el = editor();
        if (isDirty() && el && !window.confirm(label(el, 'leave'))) {
            select.value = new URL(window.location.href).searchParams.get('year') || select.querySelector('option[selected]').value;
            return;
        }
        dirty = {};
        var url = new URL(window.location.href);
        url.searchParams.set('year', select.value);
        window.location.assign(url.toString());
    });

    // ---- dialogs -------------------------------------------------------------------------------

    var modal = document.getElementById('ptModal');
    if (!modal) return;
    var suggestTimer = null;

    function teacherForm() { return modal.querySelector('form[data-tt-form]'); }

    function suggest(form) {
        var code = form.querySelector('[data-tt-code]');
        var display = form.querySelector('[data-tt-display]');
        var autoCode = form.getAttribute('data-auto') === 'true' && code.getAttribute('data-touched') !== 'true';
        var autoDisplay = display.getAttribute('data-touched') !== 'true' && (form.getAttribute('data-auto') === 'true' || display.value === '');
        if (!autoCode && !autoDisplay) return;
        var url = new URL(form.getAttribute('data-suggest'), window.location.href);
        url.searchParams.set('lastName', form.querySelector('[name="Input.LastName"]').value);
        url.searchParams.set('firstName', form.querySelector('[name="Input.FirstName"]').value);
        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) {
                if (!data) return;
                if (autoCode && code.getAttribute('data-touched') !== 'true') code.value = data.code;
                if (autoDisplay && display.getAttribute('data-touched') !== 'true') display.value = data.displayName;
            });
    }

    function prefill(form, select) {
        var box = form.querySelector('[data-tt-user-message]');
        var identity = form.querySelectorAll('[data-tt-identity]');
        identity.forEach(function (input) { input.readOnly = false; });
        if (box) box.hidden = true;
        if (!select.value) return;
        var url = new URL(form.getAttribute('data-userinfo'), window.location.href);
        url.searchParams.set('userId', select.value);
        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
            .then(function (r) { return r.ok ? r.json() : null; })
            .then(function (data) {
                if (!data) return;
                var map = { 'Input.LastName': data.lastName, 'Input.FirstName': data.firstName, 'Input.Title': data.title, 'Input.Email': data.email, 'Input.Phone': data.phone };
                Object.keys(map).forEach(function (name) {
                    var input = form.querySelector('[name="' + name + '"]');
                    // An existing identity replaces the fields; otherwise only the empty fields are filled.
                    if (input && (data.hasIdentity || (!input.value && map[name]))) input.value = map[name] || '';
                });
                if (data.identityShared) identity.forEach(function (input) { input.readOnly = true; });
                if (box && data.message) { box.textContent = data.message; box.hidden = false; }
                suggest(form);
            });
    }

    modal.addEventListener('input', function (event) {
        var form = teacherForm();
        if (!form) return;
        var t = event.target;
        if (t.matches('[data-tt-code], [data-tt-display]')) t.setAttribute('data-touched', 'true');
        if (t.matches('[data-tt-name]')) {
            clearTimeout(suggestTimer);
            suggestTimer = setTimeout(function () { suggest(form); }, 300);
        }
        if (t.matches('[data-tt-subject-filter]')) {
            var term = t.value.trim().toLowerCase();
            form.querySelectorAll('[data-tt-subjects] .pt-tt-subject[data-search]').forEach(function (row) {
                row.hidden = term !== '' && row.getAttribute('data-search').indexOf(term) === -1;
            });
        }
    });

    modal.addEventListener('change', function (event) {
        var t = event.target;
        var form = teacherForm();
        if (form) {
            if (t.matches('[data-tt-user]')) prefill(form, t);
            // The star chooses the primary subject and associates it; unchecking the primary clears the star.
            if (t.matches('input[name="Input.PrimarySubjectId"]') && t.value) {
                var box = form.querySelector('input[name="Input.SubjectIds"][value="' + t.value + '"]');
                if (box) box.checked = true;
            }
            if (t.matches('input[name="Input.SubjectIds"]') && !t.checked) {
                var star = form.querySelector('input[name="Input.PrimarySubjectId"][value="' + t.value + '"]');
                if (star && star.checked) form.querySelector('input[name="Input.PrimarySubjectId"][value=""]').checked = true;
            }
        }
        var copy = modal.querySelector('form[data-tt-copy]');
        if (copy) {
            if (t.matches('[data-tt-copy-source]')) {
                var url = new URL(copy.getAttribute('data-preview'), window.location.href);
                url.searchParams.set('source', t.value);
                window.ptModal.open(url.toString());
            }
            if (t.matches('[data-tt-overwrite]')) {
                var confirm = copy.querySelector('[data-tt-confirm]');
                confirm.hidden = !t.checked;
                if (!t.checked) confirm.querySelector('input').checked = false;
            }
        }
    });

    // The dialog reopens on the tab where it was (after a validation error).
    modal.addEventListener('shown.bs.tab', function (event) {
        var form = teacherForm();
        var input = form && form.querySelector('[data-tt-section]');
        if (input) input.value = event.target.getAttribute('data-section');
    });

    new MutationObserver(function () {
        modal.querySelector('.modal-dialog').classList.toggle('modal-xl', !!modal.querySelector('[data-pt-wide]'));
    }).observe(modal.querySelector('.modal-content'), { childList: true });
})();
