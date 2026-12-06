import { api } from '../api.js';
import { el, emptyState, formatDateTime, options, pageHeader, table, toast } from '../ui.js';

const ENTITIES = [
    { id: 'Employee', name: 'Employees' },
    { id: 'Department', name: 'Departments' },
    { id: 'Role', name: 'Roles' },
    { id: 'User', name: 'Users' },
];
const PAGE_SIZE = 25;

export async function auditView() {
    const state = { entityName: '', page: 1 };
    // Resolve DepartmentId/RoleId values to names where the item still exists.
    const [departments, roles] = await Promise.all([api.departments.list(), api.roles.list()]);
    const names = {
        DepartmentId: new Map(departments.map((d) => [String(d.id), d.name])),
        RoleId: new Map(roles.map((r) => [String(r.id), r.name])),
    };
    const show = (property, value) => {
        if (value === null || value === undefined) return '—';
        const name = names[property]?.get(String(value));
        return name ? `${name} (#${value})` : value;
    };
    const results = el('div', { class: 'card' });

    async function refresh() {
        try {
            const data = await api.auditLogs.list({ entityName: state.entityName, page: state.page, pageSize: PAGE_SIZE });
            results.replaceChildren(...render(data));
        } catch (e) {
            toast(e.message, 'error');
        }
    }

    function render({ items, page, totalCount }) {
        if (items.length === 0) {
            return [emptyState('Nothing recorded yet', 'Every create, update and delete will show up here.')];
        }
        const pages = Math.max(1, Math.ceil(totalCount / PAGE_SIZE));
        return [
            table([
                { label: 'When', render: (a) => formatDateTime(a.timestamp), class: 'nowrap' },
                { label: 'Who', render: (a) => a.userEmail ?? 'System' },
                { label: 'Action', render: (a) => el('span', { class: `badge ${a.action.toLowerCase()}` }, a.action) },
                { label: 'Record', render: (a) => `${a.entityName} #${a.entityId}`, class: 'nowrap' },
                { label: 'Changes', render: (a) => renderChanges(a) },
            ], items),
            el('div', { class: 'pager' },
                el('span', { class: 'muted' }, `Page ${page} of ${pages} · ${totalCount} entries`),
                el('span', { class: 'toolbar' },
                    el('button', { type: 'button', class: 'btn btn-secondary', disabled: page <= 1, onClick: () => { state.page--; refresh(); } }, 'Previous'),
                    el('button', { type: 'button', class: 'btn btn-secondary', disabled: page >= pages, onClick: () => { state.page++; refresh(); } }, 'Next'))),
        ];
    }

    function renderChanges(entry) {
        let changes;
        try {
            changes = JSON.parse(entry.changedData ?? '[]');
        } catch {
            return entry.changedData;
        }
        return el('ul', { class: 'changes' }, changes.map((c) => el('li', {},
            el('code', {}, c.Property), ': ',
            entry.action === 'Create' ? el('ins', {}, show(c.Property, c.NewValue))
                : entry.action === 'Delete' ? el('del', {}, show(c.Property, c.OldValue))
                    : [el('del', {}, show(c.Property, c.OldValue)), ' → ', el('ins', {}, show(c.Property, c.NewValue))])));
    }

    const entityFilter = el('select', {
        'aria-label': 'Filter by record type',
        onChange: (event) => { state.entityName = event.target.value; state.page = 1; refresh(); },
    }, options(ENTITIES, '', 'All records'));

    await refresh();
    return el('section', {},
        pageHeader('Audit log', 'Who changed what, and when. Entries cannot be edited or deleted.', entityFilter),
        results);
}
