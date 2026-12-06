// Small DOM helpers. Everything is built with createElement/textContent so that
// data coming from the API is never interpreted as HTML.

/**
 * el('button', { class: 'btn', onClick: fn, type: 'button' }, 'Save')
 * Props: class, text, dataset, on<Event> handlers; anything else becomes an attribute
 * (false/null/undefined skip it, true sets it empty).
 */
export function el(tag, props = {}, ...children) {
    const node = document.createElement(tag);
    for (const [key, value] of Object.entries(props ?? {})) {
        if (value === undefined || value === null || value === false) continue;
        if (key === 'class') node.className = value;
        else if (key === 'text') node.textContent = value;
        else if (key === 'dataset') Object.assign(node.dataset, value);
        else if (key.startsWith('on') && typeof value === 'function') node.addEventListener(key.slice(2).toLowerCase(), value);
        else if (key === 'value') node.value = value;
        else node.setAttribute(key, value === true ? '' : value);
    }
    append(node, children);
    return node;
}

function append(node, children) {
    for (const child of children.flat(Infinity)) {
        if (child === undefined || child === null || child === false) continue;
        node.append(child instanceof Node ? child : document.createTextNode(String(child)));
    }
}

export function clear(node) {
    node.replaceChildren();
    return node;
}

// ---------- Formatting ----------
const dateFormat = new Intl.DateTimeFormat(undefined, { year: 'numeric', month: 'short', day: 'numeric' });
const dateTimeFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' });

/** "2021-03-15" (no time zone) -> "Mar 15, 2021", without shifting the day. */
export function formatDate(isoDate) {
    if (!isoDate) return '';
    const [y, m, d] = isoDate.slice(0, 10).split('-').map(Number);
    return dateFormat.format(new Date(y, m - 1, d));
}

export function formatDateTime(iso) {
    return iso ? dateTimeFormat.format(new Date(iso)) : '';
}

export function todayIso() {
    const d = new Date();
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

export function initials(name = '') {
    return name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0].toUpperCase()).join('') || '?';
}

// ---------- Toasts ----------
export function toast(message, type = 'info') {
    const container = document.getElementById('toasts');
    const node = el('div', { class: `toast ${type}`, role: type === 'error' ? 'alert' : 'status' }, message);
    container.append(node);
    setTimeout(() => node.remove(), type === 'error' ? 6000 : 3500);
}

// ---------- Modal dialogs ----------
const modal = () => document.getElementById('modal');

export function closeModal() {
    if (modal().open) modal().close();
}

function openModal(title, body, footer) {
    const dialog = modal();
    clear(dialog).append(
        ...[el('div', { class: 'modal-header' }, el('h2', { id: 'modal-title' }, title)), body, footer].filter(Boolean),
    );
    dialog.showModal();
    return dialog;
}

/** Resolves true when the user confirms, false otherwise. */
export function confirmDialog({ title, message, confirmLabel = 'Confirm', danger = false }) {
    return new Promise((resolve) => {
        const dialog = modal();
        let result = false;
        const confirm = el('button', {
            type: 'button',
            class: `btn ${danger ? 'btn-danger' : 'btn-primary'}`,
            onClick: () => { result = true; dialog.close(); },
        }, confirmLabel);
        openModal(
            title,
            el('div', { class: 'modal-body' }, el('p', {}, message)),
            el('div', { class: 'modal-footer' },
                el('button', { type: 'button', class: 'btn btn-secondary', onClick: () => dialog.close() }, 'Cancel'),
                confirm),
        );
        dialog.addEventListener('close', () => resolve(result), { once: true });
        confirm.focus();
    });
}

/**
 * Opens a form in a modal. `fields` is a list of nodes (use field()).
 * `onSubmit(values)` may throw an ApiError; its field errors are shown inline.
 */
export function formDialog({ title, fields, submitLabel = 'Save', onSubmit, wide = true }) {
    const errorBox = el('div', { class: 'form-error', role: 'alert', hidden: true });
    const submit = el('button', { type: 'submit', class: 'btn btn-primary' }, submitLabel);
    const form = el('form', { novalidate: true },
        el('div', { class: 'modal-body' }, errorBox, el('div', { class: wide ? 'form-grid' : '' }, fields)),
        el('div', { class: 'modal-footer' },
            el('button', { type: 'button', class: 'btn btn-secondary', onClick: closeModal }, 'Cancel'),
            submit),
    );

    form.addEventListener('submit', async (event) => {
        event.preventDefault();
        clearErrors(form, errorBox);
        if (!form.checkValidity()) {
            showNativeErrors(form);
            return;
        }
        submit.disabled = true;
        try {
            await onSubmit(formValues(form));
            closeModal();
        } catch (error) {
            showErrors(form, errorBox, error);
        } finally {
            submit.disabled = false;
        }
    });

    openModal(title, form, null);
    form.querySelector('input, select')?.focus();
}

/** A labelled input/select. `control` is an <input> or <select> element. */
export function field(label, control, { span2 = false, hint } = {}) {
    return el('label', { class: `field${span2 ? ' span-2' : ''}` },
        el('span', {}, label),
        control,
        hint ? el('small', { class: 'muted' }, hint) : null,
        el('small', { class: 'error', hidden: true }));
}

export function options(items, selectedId, placeholder) {
    return [
        placeholder ? el('option', { value: '' }, placeholder) : null,
        ...items.map((i) => el('option', { value: i.id, selected: String(i.id) === String(selectedId) }, i.name)),
    ];
}

function formValues(form) {
    const values = {};
    for (const [key, value] of new FormData(form).entries()) values[key] = typeof value === 'string' ? value.trim() : value;
    return values;
}

function clearErrors(form, errorBox) {
    errorBox.hidden = true;
    for (const control of form.querySelectorAll('[aria-invalid]')) control.removeAttribute('aria-invalid');
    for (const small of form.querySelectorAll('small.error')) { small.hidden = true; small.textContent = ''; }
}

/** Marks a control invalid; returns false if it has no inline slot for the message. */
function setFieldError(control, message) {
    control.setAttribute('aria-invalid', 'true');
    const small = control.closest('.field')?.querySelector('small.error');
    if (!small) return false;
    small.textContent = message;
    small.hidden = false;
    return true;
}

function showNativeErrors(form) {
    let first;
    for (const control of form.querySelectorAll('input, select')) {
        if (!control.validity.valid) {
            setFieldError(control, control.validationMessage);
            first ??= control;
        }
    }
    first?.focus();
}

export function showErrors(form, errorBox, error) {
    const fieldErrors = error?.fieldErrors ?? {};
    const unmatched = [];
    for (const [name, message] of Object.entries(fieldErrors)) {
        const control = form.elements.namedItem(name);
        if (!control || !setFieldError(control, message)) unmatched.push(message);
    }
    if (Object.keys(fieldErrors).length === 0 || unmatched.length) {
        errorBox.textContent = unmatched.length ? unmatched.join(' ') : (error?.message ?? 'Something went wrong.');
        errorBox.hidden = false;
    }
}

// ---------- Page scaffolding ----------
export function pageHeader(title, description, ...actions) {
    return el('div', { class: 'page-header' },
        el('div', {}, el('h1', {}, title), description ? el('p', {}, description) : null),
        actions.length ? el('div', { class: 'toolbar' }, actions) : null);
}

export function emptyState(title, text) {
    return el('div', { class: 'empty' }, el('strong', {}, title), text);
}

export function loading() {
    return el('div', { class: 'loading' }, 'Loading…');
}

/** Builds a table; `columns` = [{ label, render(row) -> Node|string, class? }]. */
export function table(columns, rows) {
    return el('div', { class: 'table-wrap' },
        el('table', { class: 'responsive' },
            el('thead', {}, el('tr', {}, columns.map((c) => el('th', { scope: 'col', class: c.class }, c.label)))),
            el('tbody', {}, rows.map((row) => el('tr', {},
                columns.map((c) => el('td', { 'data-label': c.label, class: c.class }, c.render(row))))))));
}

export function debounce(fn, ms = 250) {
    let timer;
    return (...args) => {
        clearTimeout(timer);
        timer = setTimeout(() => fn(...args), ms);
    };
}
