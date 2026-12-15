// ---------------------------------------------------------------------------
// Pages with live tabs (Timetable › Rooms and infrastructure, Education
// structure). The tab content lives in [data-pt-live] (data-src = URL of
// the content alone). After every change
// (dialog saved, activate, delete) it is fetched again with the same tab and
// filters, without reloading the page. Filters and tabs update the address
// bar, so a reload or a shared link shows the same view.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var root = document.querySelector('[data-pt-live]');
    var live = document.querySelector('[data-pt-live-status]') || document.getElementById('infra-live');
    var headers = { 'X-Requested-With': 'XMLHttpRequest' };
    var timer = null;

    function announce(message) {
        if (!message) return;
        if (live) live.textContent = message;
        var toast = document.createElement('div');
        toast.className = 'sc-toast';
        toast.setAttribute('aria-hidden', 'true');
        toast.textContent = message;
        document.body.appendChild(toast);
        setTimeout(function () { toast.classList.add('is-leaving'); }, 2200);
        setTimeout(function () { toast.remove(); }, 2700);
    }

    function showError(message) {
        if (!message) return;
        // Same dialog as the forms, so the message is read by screen readers too.
        var content = document.querySelector('#ptModal .modal-content');
        if (!content) { window.alert(message); return; }
        content.innerHTML = '<div class="modal-header"><h2 class="modal-title h5"></h2><button type="button" class="btn-close" data-bs-dismiss="modal"></button></div>' +
            '<div class="modal-body"><div class="alert alert-danger mb-0" role="alert"></div></div>';
        content.querySelector('.modal-title').textContent = (root && root.dataset.errorTitle) || '';
        content.querySelector('.alert').textContent = message;
        bootstrap.Modal.getOrCreateInstance(document.getElementById('ptModal')).show();
    }

    function contentUrl(pageUrl) {
        var url = new URL(pageUrl, window.location.href);
        return root.dataset.base + url.search;
    }

    function load(src, pushUrl, message) {
        if (!root) return Promise.resolve();
        root.setAttribute('aria-busy', 'true');
        return fetch(src, { headers: headers, credentials: 'same-origin' })
            .then(function (r) { if (!r.ok) throw new Error(r.status); return r.text(); })
            .then(function (html) {
                root.innerHTML = html;
                root.dataset.src = src;
                if (pushUrl) {
                    history.replaceState(null, '', pushUrl);
                    syncTabs(pushUrl);
                }
                announce(message);
            })
            .catch(function () { window.location.assign(pushUrl || window.location.href); })
            .finally(function () { root.removeAttribute('aria-busy'); });
    }

    // A link inside the content may lead to another tab (e.g. the profiles of a track): mark it as current.
    function syncTabs(pageUrl) {
        var tab = new URL(pageUrl, window.location.href).searchParams.get('tab');
        if (!tab) return;
        document.querySelectorAll('[data-pt-live-tab]').forEach(function (link) {
            var current = new URL(link.href, window.location.href).searchParams.get('tab') === tab;
            link.classList.toggle('is-active', current);
            if (current) link.setAttribute('aria-current', 'page'); else link.removeAttribute('aria-current');
        });
    }

    if (root) {
        root.dataset.base = root.dataset.src.split('?')[0];

        document.addEventListener('pt:live-changed', function (e) {
            load(root.dataset.src, null, e.detail && e.detail.message);
        });

        // Tabs
        document.querySelectorAll('[data-pt-live-tab]').forEach(function (link) {
            link.addEventListener('click', function (event) {
                if (event.ctrlKey || event.metaKey || event.shiftKey) return;
                event.preventDefault();
                document.querySelectorAll('[data-pt-live-tab]').forEach(function (other) {
                    var current = other === link;
                    other.classList.toggle('is-active', current);
                    if (current) other.setAttribute('aria-current', 'page'); else other.removeAttribute('aria-current');
                });
                load(link.getAttribute('data-pt-live-tab'), link.href);
            });
        });

        // Filters: applied while typing / choosing, no submit needed.
        function applyFilters(form) {
            var query = new URLSearchParams(new FormData(form));
            Array.from(query.keys()).forEach(function (key) { if (!query.get(key)) query.delete(key); });
            var pageUrl = form.action + '?' + query.toString();
            load(contentUrl(pageUrl), pageUrl);
        }
        root.addEventListener('input', function (event) {
            var form = event.target.closest('form[data-pt-live-filter]');
            if (!form) return;
            // A dependent filter (profile of a track) is cleared when its parent changes.
            var dependent = event.target.getAttribute('data-pt-filter-reset');
            if (dependent && form.elements[dependent]) form.elements[dependent].value = '';
            clearTimeout(timer);
            timer = setTimeout(function () { applyFilters(form); }, event.target.type === 'search' || event.target.type === 'number' ? 350 : 0);
        });
        root.addEventListener('submit', function (event) {
            var form = event.target.closest('form[data-pt-live-filter]');
            if (!form) return;
            event.preventDefault();
            applyFilters(form);
        });
        root.addEventListener('click', function (event) {
            var reset = event.target.closest('[data-pt-live-reset]');
            if (!reset) return;
            event.preventDefault();
            load(contentUrl(reset.href), reset.href);
        });

        // Activate / deactivate / delete buttons: posted with fetch().
        root.addEventListener('submit', function (event) {
            var form = event.target.closest('form[data-pt-live-post]');
            if (!form) return;
            event.preventDefault();
            var button = form.querySelector('button[type=submit]');
            if (button) button.disabled = true;
            fetch(form.action, { method: 'POST', body: new FormData(form), headers: headers, credentials: 'same-origin' })
                .then(function (r) {
                    var type = r.headers.get('Content-Type') || '';
                    if (type.indexOf('application/json') === -1) throw new Error(r.status);
                    return r.json();
                })
                .then(function (data) {
                    if (data.error) {
                        if (button) button.disabled = false;
                        showError(data.error);
                    } else {
                        load(root.dataset.src, null, data.message);
                    }
                })
                .catch(function () { window.location.reload(); });
        });
    }

    // --- Dialog helpers (content loaded into #ptModal) ---------------------
    var modal = document.getElementById('ptModal');
    if (!modal) return;

    // Travel times: the lower triangle mirrors the upper one (one value per pair).
    modal.addEventListener('input', function (event) {
        var input = event.target;
        if (input.matches('[data-pt-travel] input[data-pair]')) {
            modal.querySelectorAll('[data-pt-travel] input[data-pair="' + input.dataset.pair + '"]').forEach(function (other) {
                if (other !== input) other.value = input.value;
            });
        }
        // Color picker ↔ hex text
        var color = input.closest('[data-pt-color]');
        if (color) {
            if (input.matches('[data-pt-color-picker]')) color.querySelector('[data-pt-color-text]').value = input.value.toUpperCase();
            else if (/^#[0-9A-Fa-f]{6}$/.test(input.value)) color.querySelector('[data-pt-color-picker]').value = input.value;
        }
    });

    modal.addEventListener('change', function (event) {
        var input = event.target;
        // Room generation preview: "select all" and the save button.
        var preview = input.closest('[data-pt-genpreview]');
        if (preview) {
            var boxes = preview.querySelectorAll('input[name="Input.Selected"]');
            if (input.matches('[data-pt-checkall]')) boxes.forEach(function (b) { b.checked = input.checked; });
            var checked = Array.prototype.filter.call(boxes, function (b) { return b.checked; }).length;
            var all = preview.querySelector('[data-pt-checkall]');
            if (all) { all.checked = checked > 0 && checked === boxes.length; all.indeterminate = checked > 0 && checked < boxes.length; }
            var save = modal.querySelector('button[name=mode][value=save]');
            if (save) save.disabled = checked === 0;
        }
        // Quick setup: a changed choice must be previewed again before it is applied.
        if (input.closest('form[data-pt-preview-first]')) {
            var apply = modal.querySelector('button[name=mode][value=apply]');
            if (apply) apply.disabled = true;
        }
        // Deactivation: the target list is used only with "move".
        var deactivate = input.closest('[data-pt-deactivate]');
        if (deactivate) {
            var move = deactivate.querySelector('input[value=MoveRooms]');
            var target = deactivate.querySelector('select');
            if (move && target) target.disabled = !move.checked;
        }
    });
})();
