// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

// ---------------------------------------------------------------------------
// Dialog forms. Any element with data-pt-modal="url" opens the HTML returned by
// that URL in the shared #ptModal dialog. Forms inside it marked data-pt-ajax are
// posted with fetch(): a JSON { redirect } answer navigates, an HTML answer
// (validation errors) replaces the dialog content. Without JavaScript the same
// URLs serve full pages.
// ---------------------------------------------------------------------------
(function () {
    'use strict';

    var modalEl = document.getElementById('ptModal');
    if (!modalEl || !window.bootstrap) return;
    var content = modalEl.querySelector('.modal-content');
    var modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    var lastTrigger = null;

    function showError(message) {
        content.innerHTML = '<div class="modal-body"><div class="alert alert-danger mb-0" role="alert"></div></div>';
        content.querySelector('.alert').textContent = message || modalEl.dataset.loadError;
    }

    function focusFirstField() {
        var field = content.querySelector('.input-validation-error, input:not([type=hidden]):not([readonly]), select, textarea');
        if (field) field.focus();
    }

    function handleResponse(response) {
        var type = response.headers.get('Content-Type') || '';
        if (type.indexOf('application/json') !== -1) {
            return response.json().then(function (data) {
                if (data && data.error) {
                    showError(data.error);
                }
                else if (data && data.event) {
                    // The page updates itself (e.g. the school calendar), no reload.
                    modal.hide();
                    document.dispatchEvent(new CustomEvent(data.event, { detail: data }));
                }
                else if (data && data.redirect) window.location.assign(data.redirect);
                else window.location.reload();
            });
        }
        if (!response.ok && response.status !== 422) {
            throw new Error(response.status);
        }
        return response.text().then(function (html) {
            content.innerHTML = html;
            focusFirstField();
        });
    }

    function open(url, trigger) {
        lastTrigger = trigger || null;
        fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, credentials: 'same-origin' })
            .then(function (response) {
                if (!modalEl.classList.contains('show')) modal.show();
                return handleResponse(response);
            })
            .catch(function () {
                showError();
                modal.show();
            });
    }

    document.addEventListener('click', function (event) {
        var trigger = event.target.closest('[data-pt-modal]');
        if (!trigger) return;
        event.preventDefault();
        open(trigger.getAttribute('data-pt-modal'), trigger);
    });

    modalEl.addEventListener('shown.bs.modal', focusFirstField);
    modalEl.addEventListener('hidden.bs.modal', function () {
        content.innerHTML = '';
        if (lastTrigger) lastTrigger.focus();
    });

    content.addEventListener('submit', function (event) {
        var form = event.target;
        if (!form.matches('form[data-pt-ajax]')) return;
        event.preventDefault();

        var submitter = event.submitter || null;
        var action = (submitter && submitter.hasAttribute('formaction')) ? submitter.formAction : form.action;
        var buttons = form.querySelectorAll('button[type=submit]');
        buttons.forEach(function (b) { b.disabled = true; });

        // The clicked button's name/value is part of the post (e.g. mode=preview or mode=save).
        var body = new FormData(form);
        if (submitter && submitter.name && !body.has(submitter.name)) body.append(submitter.name, submitter.value);

        fetch(action, {
            method: 'POST',
            body: body,
            headers: { 'X-Requested-With': 'XMLHttpRequest' },
            credentials: 'same-origin'
        })
            .then(handleResponse)
            .catch(function () {
                buttons.forEach(function (b) { b.disabled = false; });
                showError();
            });
    });

    // Used by page scripts (school calendar) to open a dialog for a URL they build.
    window.ptModal = { open: open, hide: function () { modal.hide(); } };

    // Open a dialog on page load (e.g. "Request an institution" link from the header).
    var auto = document.querySelector('[data-pt-modal][data-pt-autoopen="true"]');
    if (auto) open(auto.getAttribute('data-pt-modal'), auto);
})();

// Confirmation for buttons with data-pt-confirm="question" (an empty value asks nothing:
// Razor keeps data-* attributes whose value is null).
document.addEventListener('click', function (event) {
    var button = event.target.closest('[data-pt-confirm]');
    var question = button && button.getAttribute('data-pt-confirm');
    if (question && !window.confirm(question)) {
        event.preventDefault();
    }
});
